namespace Ascenso.Programas.Application.Universidades.Abstracciones;

/// <summary>
/// Cifra el número de cuenta bancaria institucional en formato <c>v1:nonce:tag:ciphertext</c>
/// (AES-256-GCM) antes de persistirlo en la universidad aliada.
/// </summary>
public interface ICifradorCuentaInstitucional
{
    /// <summary>
    /// Cifra el número de cuenta si aún viene en texto plano; si ya cumple el formato
    /// versionado <c>v1:nonce:tag:ciphertext</c>, lo conserva sin doble cifrado.
    /// </summary>
    string CifrarSiEsNecesario(string numeroCuenta);
}
