using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Correo;

/// <summary>
/// Despacha un correo genérico sin PII ni datos socioeconómicos cuando el solicitante
/// no está conectado al hilo SignalR al momento de recibir una respuesta del equipo (RF-32).
/// Usa Hangfire si está registrado en el contenedor; en caso contrario ejecuta el envío directo.
/// </summary>
public sealed partial class DespachadorAvisoRespuestaOffline : IDespachadorAvisoRespuestaOffline
{
    public const string AsuntoAviso = "Tienes una nueva respuesta en tu consulta - Plataforma ASCENSO";

    private readonly IResolvedorDestinatarioCorreo _resolvedorDestinatario;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly ILogger<DespachadorAvisoRespuestaOffline> _logger;
    private readonly IBackgroundJobClient? _backgroundJobClient;

    public DespachadorAvisoRespuestaOffline(
        IResolvedorDestinatarioCorreo resolvedorDestinatario,
        IServicioCorreoElectronico servicioCorreo,
        ILogger<DespachadorAvisoRespuestaOffline> logger,
        IBackgroundJobClient? backgroundJobClient = null)
    {
        ArgumentNullException.ThrowIfNull(resolvedorDestinatario);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(logger);

        _resolvedorDestinatario = resolvedorDestinatario;
        _servicioCorreo = servicioCorreo;
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
    }

    public Task DespacharAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        if (_backgroundJobClient is not null)
        {
            _backgroundJobClient.Enqueue<DespachadorAvisoRespuestaOffline>(
                despachador => despachador.EnviarCorreoAsync(solicitud, CancellationToken.None));
            LogAvisoEncolado(_logger, solicitud.ConsultaId, solicitud.UsuarioSolicitanteId);
            return Task.CompletedTask;
        }

        return EnviarCorreoAsync(solicitud, ct);
    }

    public async Task EnviarCorreoAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var destinatario = await _resolvedorDestinatario.ResolverPorUsuarioIdAsync(
            solicitud.UsuarioSolicitanteId,
            ct);

        if (destinatario is null || !destinatario.Activo || string.IsNullOrWhiteSpace(destinatario.CorreoElectronico))
        {
            LogDestinatarioNoDisponible(_logger, solicitud.ConsultaId, solicitud.UsuarioSolicitanteId);
            return;
        }

        var tipoExpediente = solicitud.TipoReferencia == TipoReferenciaConsulta.Postulacion
            ? "postulación"
            : "beca";

        var cuerpo = string.Join(
            Environment.NewLine,
            "Hola,",
            string.Empty,
            $"El equipo de la Fundación ha respondido una consulta asociada a tu {tipoExpediente}.",
            string.Empty,
            "Para revisar la respuesta de forma segura, ingresa al portal:",
            solicitud.UrlConsulta,
            string.Empty,
            "Este es un aviso automático y no contiene información confidencial ni socioeconómica.");

        await _servicioCorreo.EnviarAsync(destinatario.CorreoElectronico, AsuntoAviso, cuerpo, ct);
        LogAvisoEnviado(_logger, solicitud.ConsultaId, solicitud.UsuarioSolicitanteId);
    }

    [LoggerMessage(
        EventId = 3231,
        Level = LogLevel.Information,
        Message = "Aviso offline de consulta {ConsultaId} encolado en Hangfire para usuario {UsuarioSolicitanteId}.")]
    private static partial void LogAvisoEncolado(
        ILogger logger,
        Guid consultaId,
        Guid usuarioSolicitanteId);

    [LoggerMessage(
        EventId = 3232,
        Level = LogLevel.Information,
        Message = "Aviso offline de consulta {ConsultaId} omitido: usuario {UsuarioSolicitanteId} sin correo activo en MS-PLT.")]
    private static partial void LogDestinatarioNoDisponible(
        ILogger logger,
        Guid consultaId,
        Guid usuarioSolicitanteId);

    [LoggerMessage(
        EventId = 3233,
        Level = LogLevel.Information,
        Message = "Aviso offline de consulta {ConsultaId} enviado al usuario {UsuarioSolicitanteId}.")]
    private static partial void LogAvisoEnviado(
        ILogger logger,
        Guid consultaId,
        Guid usuarioSolicitanteId);
}
