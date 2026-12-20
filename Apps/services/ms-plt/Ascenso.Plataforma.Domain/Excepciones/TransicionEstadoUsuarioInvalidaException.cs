namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando se intenta realizar una transición de ciclo de vida inválida sobre una cuenta de usuario.
/// </summary>
public sealed class TransicionEstadoUsuarioInvalidaException : DomainException
{
    public const string CodigoError = "TRANSICION_ESTADO_INVALIDA";

    public TransicionEstadoUsuarioInvalidaException(string mensaje)
        : base(CodigoError, 409, mensaje)
    {
    }
}
