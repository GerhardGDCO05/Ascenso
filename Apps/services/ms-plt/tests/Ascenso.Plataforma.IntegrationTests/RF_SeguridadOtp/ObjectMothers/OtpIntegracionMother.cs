using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

namespace Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp.ObjectMothers;

/// <summary>
/// Datos deterministas y espía de correo reutilizable para pruebas de integración OTP (RN-PLT-03).
/// </summary>
internal static partial class OtpIntegracionMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 22, 16, 0, 0, TimeSpan.Zero);
    public const string OperacionDefecto = "CONFIRMAR_DESEMBOLSO";
    public const string RecursoTipoDefecto = "DESEMBOLSO";
    public const string HuellaPayloadDefecto = "F1E2D3C4B5A60708090A0B0C0D0E0F10";

    public static string ExtraerCodigoDeSeisDigitos(string cuerpoCorreo)
    {
        var coincidencia = RegexCodigoSeisDigitos().Match(cuerpoCorreo);
        if (!coincidencia.Success)
        {
            throw new InvalidOperationException($"No se encontró un código OTP de 6 dígitos en el correo: '{cuerpoCorreo}'.");
        }

        return coincidencia.Value;
    }

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex RegexCodigoSeisDigitos();
}

internal sealed class ServicioCorreoOtpEspia : IServicioCorreoElectronico
{
    private readonly List<CorreoEnviadoOtp> _enviados = [];

    public IReadOnlyList<CorreoEnviadoOtp> Enviados => _enviados;

    public Exception? ExcepcionSimulada { get; set; }

    public Task EnviarAsync(
        string destinatarioCorreo,
        string asunto,
        string cuerpoTexto,
        CancellationToken ct = default)
    {
        if (ExcepcionSimulada is not null)
        {
            throw ExcepcionSimulada;
        }

        _enviados.Add(new CorreoEnviadoOtp(destinatarioCorreo, asunto, cuerpoTexto));
        return Task.CompletedTask;
    }
}

internal sealed record CorreoEnviadoOtp(
    string Destinatario,
    string Asunto,
    string Cuerpo);
