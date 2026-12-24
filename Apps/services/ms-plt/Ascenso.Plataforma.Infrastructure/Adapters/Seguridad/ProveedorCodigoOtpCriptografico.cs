using System.Globalization;
using System.Security.Cryptography;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;

/// <summary>
/// Adaptador criptográfico de generación, hashing salteado (PBKDF2-SHA256) y verificación
/// en tiempo constante de códigos OTP de 6 dígitos (RN-PLT-03).
/// </summary>
internal sealed class ProveedorCodigoOtpCriptografico : IProveedorCodigoOtp
{
    private const string VersionFormato = "v1";
    private const int IteracionesPorDefecto = 100_000;
    private const int IteracionesMinimasAceptadas = 100_000;
    private const int TamanoSaltBytes = 16;
    private const int TamanoHashBytes = 32;

    public string GenerarCodigoNumerico()
        => RandomNumberGenerator.GetInt32(0, 1_000_000)
            .ToString("D6", CultureInfo.InvariantCulture);

    public string CalcularHash(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El código OTP es obligatorio para calcular el hash.", nameof(codigo));
        }

        var codigoLimpio = codigo.Trim();
        var salt = RandomNumberGenerator.GetBytes(TamanoSaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            codigoLimpio,
            salt,
            IteracionesPorDefecto,
            HashAlgorithmName.SHA256,
            TamanoHashBytes);

        return FormattableString.Invariant(
            $"{VersionFormato}${IteracionesPorDefecto}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }

    public bool VerificarCodigo(string codigo, string codigoHash)
    {
        if (string.IsNullOrWhiteSpace(codigo) || string.IsNullOrWhiteSpace(codigoHash))
        {
            return false;
        }

        var partes = codigoHash.Trim().Split('$');
        if (partes.Length != 4
            || !string.Equals(partes[0], VersionFormato, StringComparison.Ordinal)
            || !int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iteraciones)
            || iteraciones < IteracionesMinimasAceptadas)
        {
            return false;
        }

        byte[] salt;
        byte[] hashEsperado;
        try
        {
            salt = Convert.FromBase64String(partes[2]);
            hashEsperado = Convert.FromBase64String(partes[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length < TamanoSaltBytes || hashEsperado.Length != TamanoHashBytes)
        {
            return false;
        }

        var hashCalculado = Rfc2898DeriveBytes.Pbkdf2(
            codigo.Trim(),
            salt,
            iteraciones,
            HashAlgorithmName.SHA256,
            hashEsperado.Length);

        return CryptographicOperations.FixedTimeEquals(hashCalculado, hashEsperado);
    }
}
