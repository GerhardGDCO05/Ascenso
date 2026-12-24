namespace Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;

/// <summary>
/// Puerto saliente para generación criptográfica de códigos OTP de 6 dígitos,
/// hashing seguro con salt y verificación en tiempo constante (RN-PLT-03).
/// </summary>
public interface IProveedorCodigoOtp
{
    string GenerarCodigoNumerico();

    string CalcularHash(string codigo);

    bool VerificarCodigo(string codigo, string codigoHash);
}
