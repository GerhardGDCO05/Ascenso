using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;

/// <summary>
/// Procesa una operación de asignación o reasignación del comité evaluador generando
/// un <see cref="PlazoVigilado"/> por asignación y una única <see cref="Notificacion"/> agrupada por evaluador (HU 31.1).
/// </summary>
public sealed class NotificarAsignacionEvaluadoresCommandHandler
{
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreo;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly ConstructorMensajeComite _constructorMensaje;
    private readonly IValidator<NotificarAsignacionEvaluadoresCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public NotificarAsignacionEvaluadoresCommandHandler(
        INotificacionRepository notificacionRepository,
        IPlazoVigiladoRepository plazoVigiladoRepository,
        IUnitOfWork unitOfWork,
        IResolvedorDestinatarioCorreo resolvedorCorreo,
        IServicioCorreoElectronico servicioCorreo,
        ConstructorMensajeComite constructorMensaje,
        IValidator<NotificarAsignacionEvaluadoresCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorCorreo);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(constructorMensaje);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _notificacionRepository = notificacionRepository;
        _plazoVigiladoRepository = plazoVigiladoRepository;
        _unitOfWork = unitOfWork;
        _resolvedorCorreo = resolvedorCorreo;
        _servicioCorreo = servicioCorreo;
        _constructorMensaje = constructorMensaje;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<ResultadoNotificacionAsignacionDto> EjecutarAsync(
        NotificarAsignacionEvaluadoresCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, ct);

        var notificacionesCreadas = 0;
        var correosEnviados = 0;
        var correosFallidos = 0;

        foreach (var grupoEvaluador in command.Asignaciones.GroupBy(a => a.EvaluadorId))
        {
            var evaluadorId = grupoEvaluador.Key;
            var asignacionesDistintas = grupoEvaluador
                .GroupBy(a => a.AsignacionEvaluacionId)
                .Select(g => g.First())
                .ToArray();

            var nuevasAsignaciones = new List<AsignacionEvaluadorItem>();
            foreach (var item in asignacionesDistintas)
            {
                var yaExiste = await _plazoVigiladoRepository.ExisteAsync(
                    TipoPlazoVencimiento.EvaluacionComite,
                    item.AsignacionEvaluacionId,
                    evaluadorId,
                    ct);

                if (!yaExiste)
                {
                    nuevasAsignaciones.Add(item);
                }
            }

            if (nuevasAsignaciones.Count == 0)
            {
                continue;
            }

            var ahoraUtc = _timeProvider.GetUtcNow();
            var mensajeConstruido = _constructorMensaje.ConstruirAsignacion(
                command.NombrePrograma,
                command.ProgramaBecaId,
                command.ConvocatoriaId,
                command.FechaLimiteEvaluacion,
                command.Motivo,
                nuevasAsignaciones.Select(a => a.CodigoExpediente).ToArray());

            var notificacion = Notificacion.CrearParaComite(
                UuidV7.Nuevo(ahoraUtc),
                evaluadorId,
                TipoHitoNotificacion.AsignacionComite,
                PrioridadNotificacion.Normal,
                mensajeConstruido.Titulo,
                mensajeConstruido.Mensaje,
                mensajeConstruido.AccionEsperada,
                mensajeConstruido.UrlAccion,
                Notificacion.EntidadTipoConvocatoria,
                command.ConvocatoriaId,
                UsuarioSistema.Id,
                ahoraUtc);

            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                foreach (var item in nuevasAsignaciones)
                {
                    var plazo = PlazoVigilado.Registrar(
                        UuidV7.Nuevo(ahoraUtc),
                        TipoPlazoVencimiento.EvaluacionComite,
                        item.AsignacionEvaluacionId,
                        evaluadorId,
                        command.ProgramaBecaId,
                        command.ConvocatoriaId,
                        item.CodigoExpediente,
                        command.NombrePrograma,
                        command.FechaLimiteEvaluacion,
                        UsuarioSistema.Id,
                        ahoraUtc);

                    await _plazoVigiladoRepository.AgregarAsync(plazo, token);
                }

                await _notificacionRepository.AgregarAsync(notificacion, token);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);

            notificacionesCreadas++;

            var destinatario = await _resolvedorCorreo.ResolverPorUsuarioIdAsync(evaluadorId, ct);
            var enviado = await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacion,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct);

            if (enviado)
            {
                correosEnviados++;
            }
            else
            {
                correosFallidos++;
            }
        }

        return new ResultadoNotificacionAsignacionDto(
            notificacionesCreadas,
            correosEnviados,
            correosFallidos);
    }
}
