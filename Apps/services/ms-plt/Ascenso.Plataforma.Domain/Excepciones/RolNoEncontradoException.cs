namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando el rol solicitado no existe en el catálogo de MS-PLT.
/// </summary>
public sealed class RolNoEncontradoException : DomainException
{
    public const string CodigoError = "ROL_NO_ENCONTRADO";

    public RolNoEncontradoException(Guid rolId)
        : base(CodigoError, 404, $"No se encontró el rol con identificador '{rolId}'.")
    {
        RolId = rolId;
    }

    public Guid RolId { get; }
}
