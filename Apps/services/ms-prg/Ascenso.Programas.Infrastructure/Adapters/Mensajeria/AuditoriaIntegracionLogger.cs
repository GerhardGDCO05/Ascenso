using Ascenso.Programas.Application.Auditoria.Abstracciones;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Adaptador de logging para diagnósticos de publicación hacia MS-AUD.
/// </summary>
internal sealed class AuditoriaIntegracionLogger : IAuditoriaIntegracionLogger
{
    private static readonly Action<ILogger, Guid, Guid, string, Exception?> _advertirPeriodoNoEsGuid =
        LoggerMessage.Define<Guid, Guid, string>(
            LogLevel.Warning,
            new EventId(3401, nameof(AdvertirPeriodoAcademicoNoEsGuid)),
            "Se omitió la publicación de HechoReportable (PRESUPUESTO_ASIGNADO y FONDO_DONANTE_ASIGNADO) hacia ms-aud " +
            "para el programa {ProgramaBecaId} (asignación {AsignacionId}) porque PeriodoAcademicoId '{PeriodoAcademicoId}' no es un UUID válido.");

    private readonly ILogger<AuditoriaIntegracionLogger> _logger;

    public AuditoriaIntegracionLogger(ILogger<AuditoriaIntegracionLogger> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void AdvertirPeriodoAcademicoNoEsGuid(
        Guid programaBecaId,
        Guid asignacionId,
        string periodoAcademicoId)
    {
        _advertirPeriodoNoEsGuid(_logger, programaBecaId, asignacionId, periodoAcademicoId, null);
    }
}
