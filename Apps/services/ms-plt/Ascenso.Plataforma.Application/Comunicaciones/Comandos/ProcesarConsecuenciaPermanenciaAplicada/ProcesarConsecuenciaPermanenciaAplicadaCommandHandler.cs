using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;

/// <summary>
/// Procesa idempotentemente <c>ConsecuenciaPermanenciaAplicada</c> sin mutar estados de beca:
/// notifica <c>LLAMADO_ATENCION</c> si <c>PostulanteEstudianteId</c> está presente y aplica deduplicación
/// por <c>(correlationId, becaId)</c> para <c>SUSPENSION</c> y <c>REVOCACION</c>.
/// </summary>
public sealed class ProcesarConsecuenciaPermanenciaAplicadaCommandHandler
{
    public const string NombreTipoEvento = "ConsecuenciaPermanenciaAplicada";
    public const string ConsecuenciaLlamadoAtencion = "LLAMADO_ATENCION";
    public const string ConsecuenciaSuspension = "SUSPENSION";
    public const string ConsecuenciaRevocacion = "REVOCACION";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreo;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public ProcesarConsecuenciaPermanenciaAplicadaCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorDestinatarioCorreo resolvedorCorreo,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorCorreo);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _resolvedorCorreo = resolvedorCorreo;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
    }

    public async Task<ResultadoProcesamientoEventoAcademico> EjecutarAsync(
        ProcesarConsecuenciaPermanenciaAplicadaCommand command,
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

        var consecuencia = (command.ConsecuenciaAplicada ?? string.Empty).Trim().ToUpperInvariant();
        var ahoraUtc = _timeProvider.GetUtcNow();

        var esCicloVidaBeca = consecuencia is ConsecuenciaSuspension or ConsecuenciaRevocacion;
        var esLlamadoAtencion = string.Equals(consecuencia, ConsecuenciaLlamadoAtencion, StringComparison.Ordinal);

        string? claveCorrelacion = null;
        var omitidoPorCorrelacion = false;

        if (esCicloVidaBeca)
        {
            var clave = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(
                command.CorrelationId,
                command.BecaId);

            if (await _eventosProcesadosRepository.ExistePorCorrelacionCicloVidaBecaAsync(
                command.CorrelationId,
                command.BecaId,
                clave,
                ct))
            {
                omitidoPorCorrelacion = true;
            }
            else
            {
                claveCorrelacion = clave;
            }
        }

        Notificacion? notificacionCreada = null;
        string? codigoAdvertencia = null;

        if (!esLlamadoAtencion && !esCicloVidaBeca)
        {
            codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaConsecuenciaNoReconocida;
        }
        else if (!omitidoPorCorrelacion)
        {
            if (command.PostulanteEstudianteId.HasValue && command.PostulanteEstudianteId.Value != Guid.Empty)
            {
                notificacionCreada = CrearNotificacionConsecuencia(command, consecuencia, ahoraUtc);
            }
            else
            {
                codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble;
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
                    claveCorrelacion,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(eventoProcesado, token);

                if (notificacionCreada is not null)
                {
                    await _notificacionRepository.AgregarAsync(notificacionCreada, token);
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

            if (esCicloVidaBeca && claveCorrelacion is not null)
            {
                // Carrera concurrente por clave de correlación: persistir el eventId sin emitir notificación duplicada.
                await RegistrarEventoDeduplicadoPorCorrelacionAsync(command, ahoraUtc, ct);
                return new ResultadoProcesamientoEventoAcademico(
                    Procesado: true,
                    OmitidoPorDuplicado: false,
                    PlazosCerrados: 0,
                    NotificacionesGeneradas: 0,
                    OmitidoPorCorrelacion: true);
            }

            return new ResultadoProcesamientoEventoAcademico(
                Procesado: false,
                OmitidoPorDuplicado: true,
                PlazosCerrados: 0,
                NotificacionesGeneradas: 0);
        }

        if (notificacionCreada is not null)
        {
            var destinatario = await _resolvedorCorreo.ResolverPorUsuarioIdAsync(
                notificacionCreada.UsuarioDestinatarioId,
                ct);

            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacionCreada,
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
            NotificacionesGeneradas: notificacionCreada is null ? 0 : 1,
            OmitidoPorCorrelacion: omitidoPorCorrelacion,
            CodigoAdvertencia: codigoAdvertencia);
    }

    private async Task RegistrarEventoDeduplicadoPorCorrelacionAsync(
        ProcesarConsecuenciaPermanenciaAplicadaCommand command,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                var evento = EventoIntegracionProcesado.Crear(
                    command.EventId,
                    NombreTipoEvento,
                    command.CorrelationId,
                    command.BecaId,
                    claveDeduplicacionCorrelacion: null,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(evento, token);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            // Otro hilo ya persistió el eventId.
        }
    }

    private static Notificacion CrearNotificacionConsecuencia(
        ProcesarConsecuenciaPermanenciaAplicadaCommand command,
        string consecuenciaNormalizada,
        DateTimeOffset ahoraUtc)
    {
        var titulo = consecuenciaNormalizada switch
        {
            ConsecuenciaLlamadoAtencion => "Notificación de llamado de atención académico",
            ConsecuenciaSuspension => "Notificación de consecuencia académica: suspensión",
            ConsecuenciaRevocacion => "Notificación de consecuencia académica: revocación",
            _ => "Notificación de consecuencia académica"
        };

        var mensaje =
            $"Se aplicó la consecuencia {consecuenciaNormalizada} asociada a la evaluación de permanencia "
            + $"{command.EvaluacionPermanenciaId:D} (reporte académico {command.ReporteAcademicoId:D}) "
            + $"de la beca {command.BecaId:D}.";

        return Notificacion.CrearParaSeguimientoAcademico(
            UuidV7.Nuevo(ahoraUtc),
            command.PostulanteEstudianteId!.Value,
            TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada,
            PrioridadNotificacion.Alta,
            titulo,
            mensaje,
            accionEsperada: "Revisar el detalle de la consecuencia de permanencia",
            urlAccion: null,
            Notificacion.EntidadTipoBeca,
            command.BecaId,
            UsuarioSistema.Id,
            ahoraUtc);
    }
}
