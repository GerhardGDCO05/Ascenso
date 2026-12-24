namespace Ascenso.Programas.Domain.Excepciones;

/// <summary>
/// Se lanza cuando una operación crítica requiere verificación en dos pasos (2FA) activa.
/// </summary>
public sealed class SegundoFactorRequeridoException : DomainException
{
    public const string CodigoError = "SEGUNDO_FACTOR_REQUERIDO";

    public SegundoFactorRequeridoException(string? mensaje = null)
        : base(
            CodigoError,
            401,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Se requiere autenticación con verificación en dos pasos (2FA) activa para ejecutar esta operación."
                : mensaje)
    {
    }
}
