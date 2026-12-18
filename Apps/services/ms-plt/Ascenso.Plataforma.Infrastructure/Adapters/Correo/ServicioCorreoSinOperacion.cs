using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Correo;

/// <summary>
/// Implementación no-op utilizada cuando <c>Smtp:Habilitado=false</c> (entornos locales y pruebas).
/// </summary>
internal sealed partial class ServicioCorreoSinOperacion : IServicioCorreoElectronico
{
    private readonly ILogger<ServicioCorreoSinOperacion> _logger;

    public ServicioCorreoSinOperacion(ILogger<ServicioCorreoSinOperacion> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public Task EnviarAsync(
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto,
        CancellationToken ct = default)
    {
        LogCorreoSimulado(_logger, destinatarioCorreo, asunto);
        return Task.CompletedTask;
    }

    [LoggerMessage(
        EventId = 3102,
        Level = LogLevel.Information,
        Message = "Envío SMTP deshabilitado; correo omitido para {Destinatario} con asunto '{Asunto}'.")]
    private static partial void LogCorreoSimulado(ILogger logger, string destinatario, string asunto);
}
