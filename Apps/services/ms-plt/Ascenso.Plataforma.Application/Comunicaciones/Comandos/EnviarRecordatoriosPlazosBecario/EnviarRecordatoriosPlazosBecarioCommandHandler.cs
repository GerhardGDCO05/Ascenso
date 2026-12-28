using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPlazosBecario;

/// <summary>
/// Barrido diario de recordatorios preventivos de los plazos del postulante y del becario (RF-30 / HU-30A):
/// subsanación documental, aceptación de oferta, entrega de reporte, renovación y revisión de suspensión.
/// Los días de anticipación se configuran por programa y tipo de plazo (por defecto 7 y 2 días).
/// Es idempotente por (tipo, referencia, destinatario, días) y omite los plazos cumplidos (RN-PLT-06).
/// </summary>
public sealed class EnviarRecordatoriosPlazosBecarioCommandHandler
{
    public static readonly IReadOnlyList<TipoPlazoVencimiento> TiposVigilados =
    [
        TipoPlazoVencimiento.SubsanacionDocumental,
        TipoPlazoVencimiento.AceptacionOferta,
        TipoPlazoVencimiento.EntregaReporteAcademico,
        TipoPlazoVencimiento.SolicitudRenovacion,
        TipoPlazoVencimiento.RevisionSuspension
    ];

    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly IConfiguracionRecordatorioRepository _configuracionRepository;
    private readonly IRegistroRecordatorioRepository _registroRecordatorioRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorUsuarioPostulante _resolvedorUsuario;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreoLocal;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public EnviarRecordatoriosPlazosBecarioCommandHandler(
        IPlazoVigiladoRepository plazoVigiladoRepository,
        IConfiguracionRecordatorioRepository configuracionRepository,
        IRegistroRecordatorioRepository registroRecordatorioRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorUsuarioPostulante resolvedorUsuario,
        IResolvedorDestinatarioCorreo resolvedorCorreoLocal,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(configuracionRepository);
        ArgumentNullException.ThrowIfNull(registroRecordatorioRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorUsuario);
        ArgumentNullException.ThrowIfNull(resolvedorCorreoLocal);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _plazoVigiladoRepository = plazoVigiladoRepository;
        _configuracionRepository = configuracionRepository;
        _registroRecordatorioRepository = registroRecordatorioRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _resolvedorUsuario = resolvedorUsuario;
        _resolvedorCorreoLocal = resolvedorCorreoLocal;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
    }

    public async Task<ResumenRecordatoriosPreventivosDto> EjecutarAsync(CancellationToken ct = default)
    {
        var hoyCaracas = ConstructorMensajePostulante.AFechaCaracas(_timeProvider.GetUtcNow());
        var enviados = 0;
        var omitidos = 0;

        foreach (var tipoPlazo in TiposVigilados)
        {
            var pendientes = await _plazoVigiladoRepository.ListarPendientesVigentesAsync(tipoPlazo, hoyCaracas, ct);
            if (pendientes.Count == 0)
            {
                continue;
            }

            var configuraciones = (await _configuracionRepository.ListarPorTipoAsync(tipoPlazo, ct))
                .ToDictionary(c => c.ProgramaBecaId);
            var diasPorDefecto = ConfiguracionRecordatorio.ObtenerDiasPorDefecto(tipoPlazo);

            foreach (var plazo in pendientes)
            {
                // RN-PLT-06: un plazo cumplido nunca genera recordatorio (doble verificación sobre la consulta).
                if (plazo.Cumplido)
                {
                    continue;
                }

                var diasRestantes = plazo.FechaLimite.DayNumber - hoyCaracas.DayNumber;
                var corresponde = configuraciones.TryGetValue(plazo.ProgramaBecaId, out var configuracion)
                    ? configuracion.CorrespondeEnviarRecordatorio(diasRestantes)
                    : diasPorDefecto.Contains(diasRestantes);

                if (!corresponde)
                {
                    continue;
                }

                var resultado = await EnviarAsync(plazo, diasRestantes, ct);
                if (resultado)
                {
                    enviados++;
                }
                else
                {
                    omitidos++;
                }
            }
        }

        return new ResumenRecordatoriosPreventivosDto(enviados, omitidos);
    }

    private async Task<bool> EnviarAsync(PlazoVigilado plazo, int diasRestantes, CancellationToken ct)
    {
        var yaEnviado = await _registroRecordatorioRepository.ExisteAsync(
            plazo.TipoPlazo,
            plazo.ReferenciaId,
            plazo.UsuarioDestinatarioId,
            diasRestantes,
            ct);

        if (yaEnviado)
        {
            return false;
        }

        var destinatario = await ResolverDestinatarioAsync(plazo.UsuarioDestinatarioId, ct);
        if (destinatario is { Activo: false })
        {
            return false;
        }

        var mensaje = ConstructorMensajePostulante.Recordatorio(
            plazo.TipoPlazo,
            plazo.TipoPlazo == TipoPlazoVencimiento.RevisionSuspension ? plazo.BecaId!.Value : plazo.ReferenciaId,
            plazo.CodigoExpediente,
            plazo.FechaLimite,
            diasRestantes);

        var ahoraUtc = _timeProvider.GetUtcNow();
        var notificacionId = UuidV7.Nuevo(ahoraUtc);
        var notificacion = Notificacion.CrearParaPostulante(
            notificacionId,
            plazo.UsuarioDestinatarioId,
            mensaje.TipoHito,
            mensaje.Prioridad,
            mensaje.Titulo,
            mensaje.Mensaje,
            mensaje.AccionEsperada,
            mensaje.UrlAccion,
            mensaje.EntidadTipo,
            mensaje.EntidadId,
            UsuarioSistema.Id,
            ahoraUtc);

        var registro = RegistroRecordatorio.Crear(
            UuidV7.Nuevo(ahoraUtc),
            plazo.TipoPlazo,
            plazo.ReferenciaId,
            plazo.UsuarioDestinatarioId,
            diasRestantes,
            notificacionId,
            UsuarioSistema.Id,
            UuidV7.Nuevo(ahoraUtc),
            ahoraUtc);

        var registrado = false;
        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                if (plazo.TipoPlazo == TipoPlazoVencimiento.RevisionSuspension)
                {
                    // El plazo pudo cerrarse mientras se resolvía el destinatario fuera de la transacción.
                    await _plazoVigiladoRepository.BloquearRevisionSuspensionAsync(plazo.ReferenciaId, token);
                    var vigente = await _plazoVigiladoRepository.ObtenerPorClaveAsync(
                        plazo.TipoPlazo, plazo.ReferenciaId, plazo.UsuarioDestinatarioId, token);
                    if (vigente is not { Cumplido: false } || vigente.Id != plazo.Id
                        || await _registroRecordatorioRepository.ExisteAsync(
                            plazo.TipoPlazo, plazo.ReferenciaId, plazo.UsuarioDestinatarioId, diasRestantes, token))
                    {
                        return;
                    }
                }

                await _notificacionRepository.AgregarAsync(notificacion, token);
                await _registroRecordatorioRepository.AgregarAsync(registro, token);
                await _unitOfWork.GuardarCambiosAsync(token);
                registrado = true;
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            return false;
        }

        if (!registrado)
        {
            return false;
        }

        await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
            notificacion,
            destinatario,
            _servicioCorreo,
            _unitOfWork,
            _timeProvider,
            ct,
            ConstructorMensajePostulante.ComponerCuerpoCorreo(mensaje));

        return true;
    }

    private async Task<DestinatarioCorreo?> ResolverDestinatarioAsync(Guid usuarioId, CancellationToken ct)
    {
        var externo = await _resolvedorUsuario.ResolverPorUsuarioIdAsync(usuarioId, ct);
        if (externo is not null)
        {
            return new DestinatarioCorreo(externo.UsuarioId, externo.CorreoElectronico ?? string.Empty, externo.Activo);
        }

        return await _resolvedorCorreoLocal.ResolverPorUsuarioIdAsync(usuarioId, ct);
    }
}
