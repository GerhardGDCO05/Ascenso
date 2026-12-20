namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando se intenta registrar o renombrar un rol con un código o nombre ya existente.
/// </summary>
public sealed class RolDuplicadoException : DomainException
{
    public const string CodigoError = "ROL_DUPLICADO";

    public RolDuplicadoException(string mensaje)
        : base(CodigoError, 409, mensaje)
    {
    }
}
