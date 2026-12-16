using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;

/// <summary>
/// Adaptador de auditoría RF-35 cuando RabbitMQ no está habilitado.
/// </summary>
public sealed partial class PublicadorAuditoriaSinOperacion : IPublicadorAuditoria
{
    private readonly ILogger<PublicadorAuditoriaSinOperacion> _logger;

    public PublicadorAuditoriaSinOperacion(ILogger<PublicadorAuditoriaSinOperacion> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task PublicarEventoAsync(
        EventoAuditoriaPlataforma evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();

        LogEventoAuditoria(_logger, evento.EventId, evento.Accion, evento.EntidadTipo, evento.EntidadId);
        return Task.CompletedTask;
    }

    [LoggerMessage(
        EventId = 3701,
        Level = LogLevel.Information,
        Message = "Evento de auditoría {EventId} ({Accion}) registrado en modo sin broker para {EntidadTipo} {EntidadId}.")]
    private static partial void LogEventoAuditoria(
        ILogger logger,
        Guid eventId,
        string accion,
        string entidadTipo,
        Guid entidadId);
}
