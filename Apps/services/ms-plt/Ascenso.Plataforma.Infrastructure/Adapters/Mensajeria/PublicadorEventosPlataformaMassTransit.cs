using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publica eventos de integración de MS-PLT hacia RabbitMQ mediante MassTransit.
/// </summary>
internal sealed partial class PublicadorEventosPlataformaMassTransit : IPublicadorEventosPlataforma
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<PublicadorEventosPlataformaMassTransit> _logger;

    public PublicadorEventosPlataformaMassTransit(
        IPublishEndpoint publishEndpoint,
        ILogger<PublicadorEventosPlataformaMassTransit> logger)
    {
        ArgumentNullException.ThrowIfNull(publishEndpoint);
        ArgumentNullException.ThrowIfNull(logger);

        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task PublicarRolPermisosActualizadoAsync(
        RolPermisosActualizadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = RolPermisosActualizadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogEventoPublicado(_logger, nameof(RolPermisosActualizadoPayload), sobre.EventId, evento.CodigoRol);
    }

    [LoggerMessage(
        EventId = 3721,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para el rol {CodigoRol}.")]
    private static partial void LogEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        string codigoRol);
}
