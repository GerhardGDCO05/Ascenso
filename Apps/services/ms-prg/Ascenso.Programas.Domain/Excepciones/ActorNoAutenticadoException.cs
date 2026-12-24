namespace Ascenso.Programas.Domain.Excepciones;

/// <summary>
/// Se lanza cuando no existe un identificador válido del usuario autenticado en el token de sesión.
/// </summary>
public sealed class ActorNoAutenticadoException : DomainException
{
    public const string CodigoError = "NO_AUTENTICADO";

    public ActorNoAutenticadoException(string? mensaje = null)
        : base(
            CodigoError,
            401,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se pudo identificar al usuario autenticado en el token de sesión."
                : mensaje)
    {
    }
}
