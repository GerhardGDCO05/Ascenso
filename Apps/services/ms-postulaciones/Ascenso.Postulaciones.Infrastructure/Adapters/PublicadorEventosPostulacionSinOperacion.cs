using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Adaptador desacoplado por defecto para la publicación asíncrona de eventos
/// del ciclo de vida de la postulación (<c>PostulacionRecibida</c>).
/// Registra la emisión estructurada en logs y queda listo para reemplazarse por
/// un adaptador de mensajería cuando se habilite el broker de eventos.
/// </summary>
public sealed class PublicadorEventosPostulacionSinOperacion : IPublicadorEventosPostulacion
{
    private static readonly Action<ILogger, Guid, string, Guid, DateTimeOffset, Exception?> _logPostulacionRecibida =
        LoggerMessage.Define<Guid, string, Guid, DateTimeOffset>(
            LogLevel.Information,
            new EventId(3301, nameof(PublicarPostulacionRecibidaAsync)),
            "Evento PostulacionRecibida emitido para postulación {PostulacionId} ({CodigoPostulacion}) en convocatoria {ConvocatoriaId} a las {FechaEnvio}.");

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
}
