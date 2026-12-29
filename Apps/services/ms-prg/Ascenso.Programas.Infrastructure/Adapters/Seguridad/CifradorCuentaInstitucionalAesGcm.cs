using System.Security.Cryptography;
using System.Text;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters.Seguridad;

/// <summary>
/// Cifrador AES-256-GCM para cuentas bancarias institucionales.
/// Emite el sobre versionado <c>v1:nonce:tag:ciphertext</c> en Base64.
/// </summary>
public sealed class CifradorCuentaInstitucionalAesGcm : ICifradorCuentaInstitucional
{
    public const string VariableEntornoClave = "PROGRAMAS_CUENTAS_AES_KEY_B64";
    public const string ClaveConfiguracion = "Seguridad:CuentasAesKeyB64";

    private readonly byte[] _clave;

    public CifradorCuentaInstitucionalAesGcm(string claveBase64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveBase64);
        _clave = Convert.FromBase64String(claveBase64.Trim());
        if (_clave.Length != 32)
        {
            throw new ArgumentException("La clave AES-GCM debe tener 32 bytes.", nameof(claveBase64));
        }
    }

    private CifradorCuentaInstitucionalAesGcm(byte[] clave)
    {
        _clave = clave;
    }

    public static CifradorCuentaInstitucionalAesGcm CrearDesdeConfiguracion(
        IConfiguration? configuration,
        bool permitirClaveEfimeraSiFalta)
    {
        var claveBase64 = configuration?[ClaveConfiguracion];
        if (string.IsNullOrWhiteSpace(claveBase64))
        {
            claveBase64 = Environment.GetEnvironmentVariable(VariableEntornoClave);
        }

        if (!string.IsNullOrWhiteSpace(claveBase64))
        {
            return new CifradorCuentaInstitucionalAesGcm(claveBase64);
        }

        if (!permitirClaveEfimeraSiFalta)
        {
            throw new InvalidOperationException(
                $"Falta el secreto {VariableEntornoClave} (o '{ClaveConfiguracion}') para cifrar cuentas bancarias institucionales.");
        }

        return new CifradorCuentaInstitucionalAesGcm(RandomNumberGenerator.GetBytes(32));
    }

    public string CifrarSiEsNecesario(string numeroCuenta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroCuenta);

        var limpio = numeroCuenta.Trim();
        if (FormatoSobreCuentaInstitucional.EsCompatible(limpio))
        {
            return limpio;
        }

        var nonce = RandomNumberGenerator.GetBytes(FormatoSobreCuentaInstitucional.LongitudNonceBytes);
        var plano = Encoding.UTF8.GetBytes(limpio);
        var cifrado = new byte[plano.Length];
        var tag = new byte[FormatoSobreCuentaInstitucional.LongitudTagBytes];

        try
        {
            using var aes = new AesGcm(_clave, FormatoSobreCuentaInstitucional.LongitudTagBytes);
            aes.Encrypt(nonce, plano, cifrado, tag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plano);
        }

        return $"{FormatoSobreCuentaInstitucional.Version}:{Convert.ToBase64String(nonce)}:{Convert.ToBase64String(tag)}:{Convert.ToBase64String(cifrado)}";
    }
}
