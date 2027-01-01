using System.Globalization;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;

/// <summary>
/// Resuelve los coordinadores activos del programa (<c>COORDINADOR_PROGRAMA</c>) y emite notificaciones internas
/// y correos de alerta por entrega tardía de reporte académico sin exponer PII (RN-BEC-05).
/// </summary>
public sealed class ProcesarAlertaReporteAcademicoTardioCommandHandler
{
    public const string NombreTipoEvento = "AlertaReporteAcademicoTardio";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly IResolvedorCoordinadoresPrograma _resolvedorCoordinadores;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public ProcesarAlertaReporteAcademicoTardioCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        IResolvedorCoordinadoresPrograma resolvedorCoordinadores,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(resolvedorCoordinadores);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _resolvedorCoordinadores = resolvedorCoordinadores;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
    }

    public async Task<ResultadoProcesamientoEventoAcademico> EjecutarAsync(
        ProcesarAlertaReporteAcademicoTardioCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.EventId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de evento es obligatorio.");
        }

        if (command.CorrelationId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de correlación es obligatorio.");
        }

        if (command.ReporteAcademicoId == Guid.Empty
            || command.BecaId == Guid.Empty
            || command.ProgramaBecaId == Guid.Empty
            || command.PeriodoAcademicoId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException(
                "Los identificadores de reporte académico, beca, programa y periodo académico son obligatorios.");
        }

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return new ResultadoProcesamientoEventoAcademico(
                Procesado: false,
                OmitidoPorDuplicado: true,
                PlazosCerrados: 0,
                NotificacionesGeneradas: 0);
        }

        var coordinadores = await _resolvedorCoordinadores.ListarActivosPorProgramaAsync(
            command.ProgramaBecaId,
            ct);

        var ahoraUtc = _timeProvider.GetUtcNow();
        var entregasPendientes = new List<(Notificacion Notificacion, CoordinadorProgramaDestinatario Coordinador)>();
        var codigoAdvertencia = coordinadores.Count == 0
            ? ResultadoProcesamientoEventoAcademico.AdvertenciaSinCoordinadoresActivos
            : null;

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                var eventoProcesado = EventoIntegracionProcesado.Crear(
                    command.EventId,
                    NombreTipoEvento,
                    command.CorrelationId,
                    command.BecaId,
                    claveDeduplicacionCorrelacion: null,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(eventoProcesado, token);

                var fechaLimiteTexto = command.FechaLimitePeriodo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var refReporte = FormateadorReferenciaCorreo.Formatear(
                    FormateadorReferenciaCorreo.PrefijoReporte,
                    command.ReporteAcademicoId);
                var refBeca = FormateadorReferenciaCorreo.Formatear(
                    FormateadorReferenciaCorreo.PrefijoBeca,
                    command.BecaId);
                var refPeriodo = FormateadorReferenciaCorreo.Formatear(
                    FormateadorReferenciaCorreo.PrefijoPeriodo,
                    command.PeriodoAcademicoId);
                var titulo = "Alerta: entrega tardía de reporte académico";
                var mensaje =
                    $"Se registró una entrega tardía del reporte académico {refReporte} "
                    + $"para la beca {refBeca} en el periodo académico {refPeriodo} "
                    + $"(fecha límite {fechaLimiteTexto}). Revisa el seguimiento en la sección «Reportes académicos» del portal.";

                foreach (var coordinador in coordinadores)
                {
                    var notificacion = Notificacion.CrearParaSeguimientoAcademico(
                        UuidV7.Nuevo(ahoraUtc),
                        coordinador.UsuarioDestinatarioId,
                        TipoHitoNotificacion.AlertaReporteAcademicoTardio,
                        PrioridadNotificacion.Alta,
                        titulo,
                        mensaje,
                        accionEsperada: "Revisar entrega tardía del reporte académico",
                        urlAccion: null,
                        Notificacion.EntidadTipoReporteAcademico,
                        command.ReporteAcademicoId,
                        UsuarioSistema.Id,
                        ahoraUtc);

                    await _notificacionRepository.AgregarAsync(notificacion, token);
                    entregasPendientes.Add((notificacion, coordinador));
                }

                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
            {
                return new ResultadoProcesamientoEventoAcademico(
                    Procesado: false,
                    OmitidoPorDuplicado: true,
                    PlazosCerrados: 0,
                    NotificacionesGeneradas: 0);
            }

            throw;
        }

        foreach (var (notificacion, coordinador) in entregasPendientes)
        {
            var destinatario = new DestinatarioCorreo(
                coordinador.UsuarioDestinatarioId,
                coordinador.CorreoElectronico,
                Activo: true);

            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacion,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct);
        }

        return new ResultadoProcesamientoEventoAcademico(
            Procesado: true,
            OmitidoPorDuplicado: false,
            PlazosCerrados: 0,
            NotificacionesGeneradas: entregasPendientes.Count,
            CodigoAdvertencia: codigoAdvertencia);
    }
}
