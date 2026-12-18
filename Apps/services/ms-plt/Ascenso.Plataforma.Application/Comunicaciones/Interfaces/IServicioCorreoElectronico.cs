namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Puerto saliente para enviar correos electrónicos de comunicaciones del comité evaluador.
/// </summary>
public interface IServicioCorreoElectronico
{
    Task EnviarAsync(
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto,
        CancellationToken ct = default);
}
