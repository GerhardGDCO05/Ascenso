using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Adaptador desacoplado por defecto para la publicación asíncrona de eventos
/// del ciclo de vida de la postulación (<c>PostulacionRecibida</c>, revisión y subsanación documental).
/// </summary>
public sealed class PublicadorEventosPostulacionSinOperacion : IPublicadorEventosPostulacion
{
    private static readonly Action<ILogger, Guid, string, Guid, DateTimeOffset, Exception?> _logPostulacionRecibida =
        LoggerMessage.Define<Guid, string, Guid, DateTimeOffset>(
            LogLevel.Information,
            new EventId(3301, nameof(PublicarPostulacionRecibidaAsync)),
            "Evento PostulacionRecibida emitido para postulación {PostulacionId} ({CodigoPostulacion}) en convocatoria {ConvocatoriaId} a las {FechaEnvio}.");

    private static readonly Action<ILogger, Guid, Guid, DateTimeOffset, Exception?> _logDocumentoRechazado =
        LoggerMessage.Define<Guid, Guid, DateTimeOffset>(
            LogLevel.Information,
            new EventId(3401, nameof(PublicarDocumentoRechazadoAsync)),
            "Evento DocumentoPostulacionRechazado emitido para postulación {PostulacionId}, documento requerido {DocumentoRequeridoId}, límite {FechaLimite}.");

    private static readonly Action<ILogger, Guid, Guid, int, Exception?> _logDocumentoSubsanado =
        LoggerMessage.Define<Guid, Guid, int>(
            LogLevel.Information,
            new EventId(3402, nameof(PublicarDocumentoSubsanadoAsync)),
            "Evento DocumentoPostulacionSubsanado emitido para postulación {PostulacionId}, documento requerido {DocumentoRequeridoId}, versión {Version}.");

    private static readonly Action<ILogger, Guid, DateTimeOffset, int, Exception?> _logSubsanacionReabierta =
        LoggerMessage.Define<Guid, DateTimeOffset, int>(
            LogLevel.Information,
            new EventId(3403, nameof(PublicarSubsanacionReabiertaAsync)),
            "Evento SubsanacionDocumentalReabierta emitido para postulación {PostulacionId}, nueva fecha límite {NuevaFechaLimite}, documentos reabiertos {CantidadDocumentos}.");

    private static readonly Action<ILogger, Guid, Guid, string, string, Exception?> _logDictaminadaNoElegible =
        LoggerMessage.Define<Guid, Guid, string, string>(
            LogLevel.Information,
            new EventId(4101, nameof(PublicarPostulacionDictaminadaNoElegibleAsync)),
            "Evento PostulacionDictaminadaNoElegible ({EventId}) emitido para postulación {PostulacionId} ({CodigoPostulacion}), reglas incumplidas [{Reglas}].");

    private static readonly Action<ILogger, Guid, string, Guid, Exception?> _logElegibleParaEvaluacion =
        LoggerMessage.Define<Guid, string, Guid>(
            LogLevel.Information,
            new EventId(4102, nameof(PublicarPostulacionElegibleParaEvaluacionAsync)),
            "Evento PostulacionElegibleParaEvaluacion emitido para postulación {PostulacionId} ({CodigoPostulacion}) en convocatoria {ConvocatoriaId}.");

    private static readonly Action<ILogger, Guid, Guid, string, string, Exception?> _logElegibilidadAnulada =
        LoggerMessage.Define<Guid, Guid, string, string>(
            LogLevel.Information,
            new EventId(4301, nameof(PublicarElegibilidadAnuladaPorExcepcionAsync)),
            "Evento ElegibilidadAnuladaPorExcepcion ({EventId}) emitido para postulación {PostulacionId} ({CodigoPostulacion}), estado resultante {EstadoResultante}.");

    private static readonly Action<ILogger, Guid, Guid, string, string, Exception?> _logPostulacionRetirada =
        LoggerMessage.Define<Guid, Guid, string, string>(
            LogLevel.Information,
            new EventId(5001, nameof(PublicarPostulacionRetiradaVoluntariamenteAsync)),
            "Evento PostulacionRetiradaVoluntariamente ({EventId}) emitido para postulación {PostulacionId} ({CodigoPostulacion}), estado anterior {EstadoAnterior}.");

    private readonly ILogger<PublicadorEventosPostulacionSinOperacion> _logger;

    public PublicadorEventosPostulacionSinOperacion(
        ILogger<PublicadorEventosPostulacionSinOperacion> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task PublicarPostulacionRecibidaAsync(
        PostulacionRecibidaEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logPostulacionRecibida(
            _logger,
            evento.PostulacionId,
            evento.CodigoPostulacion,
            evento.ConvocatoriaId,
            evento.FechaEnvio,
            null);

        return Task.CompletedTask;
    }

    public Task PublicarDocumentoRechazadoAsync(
        DocumentoPostulacionRechazadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logDocumentoRechazado(
            _logger,
            evento.PostulacionId,
            evento.DocumentoRequeridoId,
            evento.FechaLimiteCorreccion,
            null);

        return Task.CompletedTask;
    }

    public Task PublicarDocumentoSubsanadoAsync(
        DocumentoPostulacionSubsanadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logDocumentoSubsanado(
            _logger,
            evento.PostulacionId,
            evento.DocumentoRequeridoId,
            evento.NuevaVersion,
            null);

        return Task.CompletedTask;
    }

    public Task PublicarSubsanacionReabiertaAsync(
        SubsanacionDocumentalReabiertaEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logSubsanacionReabierta(
            _logger,
            evento.PostulacionId,
            evento.NuevaFechaLimiteCorreccion,
            evento.DocumentosReabiertosIds.Count,
            null);

        return Task.CompletedTask;
    }

    public Task PublicarPostulacionDictaminadaNoElegibleAsync(
        PostulacionDictaminadaNoElegibleEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logDictaminadaNoElegible(
            _logger,
            evento.EventId,
            evento.PostulacionId,
            evento.CodigoPostulacion,
            string.Join(",", evento.CodigosReglasIncumplidas.Select(c => c.ACodigo())),
            null);

        return Task.CompletedTask;
    }

    public Task PublicarPostulacionElegibleParaEvaluacionAsync(
        PostulacionElegibleParaEvaluacionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logElegibleParaEvaluacion(
            _logger,
            evento.PostulacionId,
            evento.CodigoPostulacion,
            evento.ConvocatoriaId,
            null);

        return Task.CompletedTask;
    }

    public Task PublicarElegibilidadAnuladaPorExcepcionAsync(
        ElegibilidadAnuladaPorExcepcionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logElegibilidadAnulada(
            _logger,
            evento.EventId,
            evento.PostulacionId,
            evento.CodigoPostulacion,
            evento.EstadoResultante.ACodigo(),
            null);

        return Task.CompletedTask;
    }

    public Task PublicarPostulacionRetiradaVoluntariamenteAsync(
        PostulacionRetiradaVoluntariamenteEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        _logPostulacionRetirada(
            _logger,
            evento.EventId,
            evento.PostulacionId,
            evento.CodigoPostulacion,
            evento.EstadoAnterior.ACodigo(),
            null);

        return Task.CompletedTask;
    }
}
