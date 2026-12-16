using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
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

    public async Task PublicarUsuarioInternoCreadoAsync(
        UsuarioInternoCreadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoCreadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(_logger, nameof(UsuarioInternoCreadoPayload), sobre.EventId, evento.UsuarioId);
    }

    public async Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoRolesActualizadosPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(
            _logger,
            nameof(UsuarioInternoRolesActualizadosPayload),
            sobre.EventId,
            evento.UsuarioId);
    }

    public async Task PublicarUsuarioInternoDesactivadoAsync(
        UsuarioInternoDesactivadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoDesactivadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(_logger, nameof(UsuarioInternoDesactivadoPayload), sobre.EventId, evento.UsuarioId);
    }

    [LoggerMessage(
        EventId = 3721,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para {Referencia}.")]
    private static partial void LogEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        string referencia);

    [LoggerMessage(
        EventId = 3722,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para el usuario {UsuarioId}.")]
    private static partial void LogUsuarioEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        Guid usuarioId);
}
