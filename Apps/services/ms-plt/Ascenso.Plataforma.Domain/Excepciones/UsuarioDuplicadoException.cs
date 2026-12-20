namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando ya existe un usuario registrado con el mismo correo electrónico o sujeto de Keycloak.
/// </summary>
public sealed class UsuarioDuplicadoException : DomainException
{
    public const string CodigoError = "USUARIO_DUPLICADO";

    public UsuarioDuplicadoException(string mensaje)
        : base(CodigoError, 409, mensaje)
    {
    }
}
