namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario interno intenta ejecutar una operación protegida sin
/// haber completado el segundo factor de autenticación (2FA) en Keycloak (RN-PLT-01).
/// </summary>
public sealed class SegundoFactorRequeridoException : DomainException
{
    public const string CodigoError = "SEGUNDO_FACTOR_REQUERIDO";

    public SegundoFactorRequeridoException(string? mensaje = null)
        : base(
            CodigoError,
            401,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Se requiere autenticación con segundo factor (2FA) activo en Keycloak para ejecutar esta operación."
                : mensaje)
    {
    }
}
