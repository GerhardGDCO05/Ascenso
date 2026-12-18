using System.Net;
using System.Net.Mail;
using System.Text;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Correo;

/// <summary>
/// Adaptador SMTP basado en <see cref="SmtpClient"/> de .NET sin dependencias externas adicionales.
/// </summary>
internal sealed partial class ServicioCorreoSmtp : IServicioCorreoElectronico
{
    private readonly OpcionesSmtp _opciones;
    private readonly ILogger<ServicioCorreoSmtp> _logger;

    public ServicioCorreoSmtp(
        OpcionesSmtp opciones,
        ILogger<ServicioCorreoSmtp> logger)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _opciones = opciones;
        _logger = logger;
    }

    public async Task EnviarAsync(
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto,
        CancellationToken ct = default)
    {
        using var mensaje = ConstruirMensaje(_opciones, destinatarioCorreo, asunto, cuerpoTexto);
        using var cliente = new SmtpClient(_opciones.Host, _opciones.Puerto)
        {
            EnableSsl = _opciones.UsarSsl,
            Timeout = Math.Max(1, _opciones.TimeoutSegundos) * 1000
        };

        if (!string.IsNullOrWhiteSpace(_opciones.Usuario))
        {
            cliente.Credentials = new NetworkCredential(_opciones.Usuario, _opciones.Contrasena ?? string.Empty);
        }

        try
        {
            await cliente.SendMailAsync(mensaje, ct);
            LogCorreoEnviado(_logger, destinatarioCorreo, _opciones.Host, _opciones.Puerto);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogErrorEnvioCorreo(_logger, _opciones.Host, _opciones.Puerto, ex);
            throw;
        }
    }

    internal static MailMessage ConstruirMensaje(
        OpcionesSmtp opciones,
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto)
    {
        ArgumentNullException.ThrowIfNull(opciones);

        if (string.IsNullOrWhiteSpace(destinatarioCorreo))
        {
            throw new ArgumentException("El correo del destinatario es obligatorio.", nameof(destinatarioCorreo));
        }

        var mensaje = new MailMessage
        {
            From = new MailAddress(opciones.RemitenteDireccion, opciones.RemitenteNombre, Encoding.UTF8),
            Subject = asunto,
            SubjectEncoding = Encoding.UTF8,
            Body = cuerpoTexto,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        mensaje.To.Add(new MailAddress(destinatarioCorreo.Trim()));
        return mensaje;
    }

    [LoggerMessage(
        EventId = 3101,
        Level = LogLevel.Information,
        Message = "Correo enviado a {Destinatario} mediante {Host}:{Puerto}.")]
    private static partial void LogCorreoEnviado(ILogger logger, string destinatario, string host, int puerto);

    [LoggerMessage(
        EventId = 3103,
        Level = LogLevel.Warning,
        Message = "Error al enviar correo mediante servidor SMTP {Host}:{Puerto}. La notificación quedará marcada como fallida.")]
    private static partial void LogErrorEnvioCorreo(ILogger logger, string host, int puerto, Exception excepcion);
}
