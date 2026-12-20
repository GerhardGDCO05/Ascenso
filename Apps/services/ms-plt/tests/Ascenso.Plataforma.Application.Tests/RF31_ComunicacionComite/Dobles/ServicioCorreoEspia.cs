using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.Dobles;

/// <summary>
/// Registro de un correo capturado por el espía de envíos SMTP en pruebas de aplicación.
/// </summary>
internal sealed record CorreoEnviadoRegistro(string Destinatario, string Asunto, string Cuerpo);

/// <summary>
/// Spy reutilizable para inspeccionar correos salientes en pruebas de aplicación (RF-31).
/// </summary>
internal sealed class ServicioCorreoEspia : IServicioCorreoElectronico
{
    private readonly Func<string, Exception?>? _falloPorDestinatario;

    public ServicioCorreoEspia(Func<string, Exception?>? falloPorDestinatario = null)
    {
        _falloPorDestinatario = falloPorDestinatario;
    }

    public List<CorreoEnviadoRegistro> Enviados { get; } = [];

    public Task EnviarAsync(
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto,
        CancellationToken ct = default)
    {
        var fallo = _falloPorDestinatario?.Invoke(destinatarioCorreo);
        if (fallo is not null)
        {
            throw fallo;
        }

        Enviados.Add(new CorreoEnviadoRegistro(destinatarioCorreo, asunto, cuerpoTexto));
        return Task.CompletedTask;
    }
}
