namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando el usuario solicitado no existe en el registro de identidad de MS-PLT.
/// </summary>
public sealed class UsuarioNoEncontradoException : DomainException
{
    public const string CodigoError = "USUARIO_NO_ENCONTRADO";

    public UsuarioNoEncontradoException(Guid usuarioId)
        : base(CodigoError, 404, $"No se encontró el usuario interno con identificador '{usuarioId}'.")
    {
        UsuarioId = usuarioId;
    }

    public Guid UsuarioId { get; }
}
