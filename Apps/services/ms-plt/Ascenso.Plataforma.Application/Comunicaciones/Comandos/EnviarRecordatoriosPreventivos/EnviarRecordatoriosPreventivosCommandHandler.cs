using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;

/// <summary>
/// Evalúa los plazos pendientes del comité en zona horaria <c>America/Caracas</c> (UTC-4)
/// y despacha recordatorios preventivos agrupados e idempotentes (HU 31.2 / RN-PLT-06).
/// </summary>
public sealed class EnviarRecordatoriosPreventivosCommandHandler
{
    private static readonly TimeSpan _desfaseCaracas = TimeSpan.FromHours(-4);

    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly IConfiguracionRecordatorioRepository _configuracionRepository;
    private readonly IRegistroRecordatorioRepository _registroRecordatorioRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreo;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly ConstructorMensajeComite _constructorMensaje;
    private readonly TimeProvider _timeProvider;

    public EnviarRecordatoriosPreventivosCommandHandler(
        IPlazoVigiladoRepository plazoVigiladoRepository,
        IConfiguracionRecordatorioRepository configuracionRepository,
        IRegistroRecordatorioRepository registroRecordatorioRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorDestinatarioCorreo resolvedorCorreo,
        IServicioCorreoElectronico servicioCorreo,
        ConstructorMensajeComite constructorMensaje,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(configuracionRepository);
        ArgumentNullException.ThrowIfNull(registroRecordatorioRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorCorreo);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(constructorMensaje);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _plazoVigiladoRepository = plazoVigiladoRepository;
        _configuracionRepository = configuracionRepository;
        _registroRecordatorioRepository = registroRecordatorioRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _resolvedorCorreo = resolvedorCorreo;
        _servicioCorreo = servicioCorreo;
        _constructorMensaje = constructorMensaje;
        _timeProvider = timeProvider;
    }

    public async Task<ResumenRecordatoriosPreventivosDto> EjecutarAsync(
        EnviarRecordatoriosPreventivosCommand? command = null,
        CancellationToken ct = default)
    {
        _ = command;

        var ahoraUtc = _timeProvider.GetUtcNow();
        var hoyCaracas = DateOnly.FromDateTime(ahoraUtc.ToOffset(_desfaseCaracas).DateTime);

        var plazosPendientes = await _plazoVigiladoRepository.ListarPendientesVigentesAsync(
            TipoPlazoVencimiento.EvaluacionComite,
            hoyCaracas,
            ct);

        if (plazosPendientes.Count == 0)
        {
            return new ResumenRecordatoriosPreventivosDto(0, 0);
        }

        var configuracionesPorPrograma = (await _configuracionRepository.ListarPorTipoAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ct))
            .ToDictionary(c => c.ProgramaBecaId);

        var enviados = 0;
        var omitidosPorIdempotencia = 0;

        var grupos = plazosPendientes.GroupBy(p => (
            p.UsuarioDestinatarioId,
            p.ProgramaBecaId,
            p.ConvocatoriaId,
            p.FechaLimite));

        foreach (var grupo in grupos)
        {
            IReadOnlyList<int> diasConfigurados;
            if (configuracionesPorPrograma.TryGetValue(grupo.Key.ProgramaBecaId, out var configuracion))
            {
                if (!configuracion.Activo)
                {
                    continue;
                }

                diasConfigurados = configuracion.DiasAnticipacion;
            }
            else
            {
                diasConfigurados = ConfiguracionRecordatorio.DiasAnticipacionPorDefecto;
            }

            var diasRestantes = grupo.Key.FechaLimite.DayNumber - hoyCaracas.DayNumber;
            if (!diasConfigurados.Contains(diasRestantes))
            {
                continue;
            }

            var destinatario = await _resolvedorCorreo.ResolverPorUsuarioIdAsync(
                grupo.Key.UsuarioDestinatarioId,
                ct);

            if (destinatario is { Activo: false })
            {
                continue;
            }

            var yaEnviado = await _registroRecordatorioRepository.ExisteAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                grupo.Key.ConvocatoriaId,
                grupo.Key.UsuarioDestinatarioId,
                diasRestantes,
                ct);

            if (yaEnviado)
            {
                omitidosPorIdempotencia++;
                continue;
            }

            var primerPlazo = grupo.First();
            var cantidadPendientes = grupo.Count();
            var mensajeConstruido = _constructorMensaje.ConstruirRecordatorio(
                primerPlazo.NombrePrograma,
                grupo.Key.ProgramaBecaId,
                grupo.Key.ConvocatoriaId,
                grupo.Key.FechaLimite,
                cantidadPendientes,
                diasRestantes);

            var prioridad = diasRestantes <= 2
                ? PrioridadNotificacion.Alta
                : PrioridadNotificacion.Normal;

            var momentoCreacion = _timeProvider.GetUtcNow();
            var notificacionId = UuidV7.Nuevo(momentoCreacion);
            var notificacion = Notificacion.CrearParaComite(
                notificacionId,
                grupo.Key.UsuarioDestinatarioId,
                TipoHitoNotificacion.RecordatorioEvaluacionComite,
                prioridad,
                mensajeConstruido.Titulo,
                mensajeConstruido.Mensaje,
                mensajeConstruido.AccionEsperada,
                mensajeConstruido.UrlAccion,
                Notificacion.EntidadTipoConvocatoria,
                grupo.Key.ConvocatoriaId,
                UsuarioSistema.Id,
                momentoCreacion);

            var registro = RegistroRecordatorio.Crear(
                UuidV7.Nuevo(momentoCreacion),
                TipoPlazoVencimiento.EvaluacionComite,
                grupo.Key.ConvocatoriaId,
                grupo.Key.UsuarioDestinatarioId,
                diasRestantes,
                notificacionId,
                UsuarioSistema.Id,
                UuidV7.Nuevo(momentoCreacion),
                momentoCreacion);

            try
            {
                await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
                {
                    await _notificacionRepository.AgregarAsync(notificacion, token);
                    await _registroRecordatorioRepository.AgregarAsync(registro, token);
                    await _unitOfWork.GuardarCambiosAsync(token);
                }, ct);
            }
            catch (ExcepcionConflictoConcurrencia)
            {
                omitidosPorIdempotencia++;
                continue;
            }

            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacion,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct);

            enviados++;
        }

        return new ResumenRecordatoriosPreventivosDto(enviados, omitidosPorIdempotencia);
    }
}
