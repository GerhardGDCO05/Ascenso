using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Adaptador de registro de fallos no fatales de publicación de eventos de auditoría post-commit (S-9)
/// respaldado por <see cref="ILogger{TCategoryName}"/>.
/// </summary>
public sealed partial class RegistradorFalloAuditoriaLogger : IRegistradorFalloAuditoria
{
    private readonly ILogger<RegistradorFalloAuditoriaLogger> _logger;

    public RegistradorFalloAuditoriaLogger(ILogger<RegistradorFalloAuditoriaLogger> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void RegistrarErrorPublicacion(string accion, Guid conflictoInteresId, Exception excepcion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accion);
        ArgumentNullException.ThrowIfNull(excepcion);

        LogErrorPublicacionAuditoria(_logger, accion, conflictoInteresId, excepcion);
    }

    [LoggerMessage(
        EventId = 3901,
        Level = LogLevel.Error,
        Message = "No se pudo publicar el evento de auditoría {Accion} para el conflicto de interés {ConflictoInteresId} tras confirmar la transacción.")]
    private static partial void LogErrorPublicacionAuditoria(
        ILogger logger,
        string accion,
        Guid conflictoInteresId,
        Exception excepcion);
}
