using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;

/// <summary>
/// Procesa con patrón lector tolerante <c>EvaluacionPermanenciaRegistrada</c>: ante incumplimiento alerta a los
/// coordinadores activos del programa si <c>ProgramaBecaId</c> está presente; ante cumplimiento solo deduplica.
/// </summary>
public sealed class ProcesarEvaluacionPermanenciaRegistradaCommandHandler
{
    public const string NombreTipoEvento = "EvaluacionPermanenciaRegistrada";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly IResolvedorCoordinadoresPrograma _resolvedorCoordinadores;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public ProcesarEvaluacionPermanenciaRegistradaCommandHandler(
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
        ProcesarEvaluacionPermanenciaRegistradaCommand command,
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

        if (command.EvaluacionPermanenciaId == Guid.Empty
            || command.ReporteAcademicoId == Guid.Empty
            || command.BecaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException(
                "Los identificadores de evaluación de permanencia, reporte académico y beca son obligatorios.");
        }

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return new ResultadoProcesamientoEventoAcademico(
                Procesado: false,
                OmitidoPorDuplicado: true,
                PlazosCerrados: 0,
                NotificacionesGeneradas: 0);
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var entregasPendientes = new List<(Notificacion Notificacion, CoordinadorProgramaDestinatario Coordinador)>();
        string? codigoAdvertencia = null;
        IReadOnlyList<CoordinadorProgramaDestinatario> coordinadores = [];

        if (!command.CumpleCondiciones)
        {
            if (!command.ProgramaBecaId.HasValue || command.ProgramaBecaId.Value == Guid.Empty)
            {
                codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaProgramaBecaNoInformado;
            }
            else
            {
                coordinadores = await _resolvedorCoordinadores.ListarActivosPorProgramaAsync(
                    command.ProgramaBecaId.Value,
                    ct);

                if (coordinadores.Count == 0)
                {
                    codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaSinCoordinadoresActivos;
                }
            }
        }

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

                if (coordinadores.Count > 0)
                {
                    var consecuencia = string.IsNullOrWhiteSpace(command.ConsecuenciaRecomendada)
                        ? "SIN_DEFINIR"
                        : command.ConsecuenciaRecomendada.Trim().ToUpperInvariant();

                    var refEvaluacion = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoEvaluacion,
                        command.EvaluacionPermanenciaId);
                    var refReporte = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoReporte,
                        command.ReporteAcademicoId);
                    var refBeca = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoBeca,
                        command.BecaId);

                    var titulo = "Alerta: incumplimiento en evaluación de permanencia";
                    var mensaje =
                        $"La evaluación de permanencia {refEvaluacion} del reporte académico {refReporte} "
                        + $"para la beca {refBeca} registró incumplimiento de condiciones. "
                        + $"Consecuencia recomendada: {consecuencia}. Revisa el caso en la sección «Reportes académicos» del portal.";

                    foreach (var coordinador in coordinadores)
                    {
                        var notificacion = Notificacion.CrearParaSeguimientoAcademico(
                            UuidV7.Nuevo(ahoraUtc),
                            coordinador.UsuarioDestinatarioId,
                            TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento,
                            PrioridadNotificacion.Alta,
                            titulo,
                            mensaje,
                            accionEsperada: "Revisar evaluación de permanencia y consecuencia recomendada",
                            urlAccion: null,
                            Notificacion.EntidadTipoEvaluacionPermanencia,
                            command.EvaluacionPermanenciaId,
                            UsuarioSistema.Id,
                            ahoraUtc);

                        await _notificacionRepository.AgregarAsync(notificacion, token);
                        entregasPendientes.Add((notificacion, coordinador));
                    }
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
