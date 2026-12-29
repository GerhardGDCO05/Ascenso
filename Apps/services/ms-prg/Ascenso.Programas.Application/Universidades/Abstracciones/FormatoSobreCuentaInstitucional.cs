namespace Ascenso.Programas.Application.Universidades.Abstracciones;

/// <summary>
/// Valida el formato versionado <c>v1:&lt;nonce_b64&gt;:&lt;tag_b64&gt;:&lt;ciphertext_b64&gt;</c>
/// (AES-256-GCM) esperado por el contrato interno de cuenta institucional hacia <c>MS-BEC</c>.
/// </summary>
public static class FormatoSobreCuentaInstitucional
{
    public const string Version = "v1";
    public const int LongitudNonceBytes = 12;
    public const int LongitudTagBytes = 16;

    public static bool EsCompatible(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor) || valor.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var partes = valor.Split(':');
        if (partes.Length != 4 || partes[0] != Version)
        {
            return false;
        }

        try
        {
            return Convert.FromBase64String(partes[1]).Length == LongitudNonceBytes
                && Convert.FromBase64String(partes[2]).Length == LongitudTagBytes
                && Convert.FromBase64String(partes[3]).Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
