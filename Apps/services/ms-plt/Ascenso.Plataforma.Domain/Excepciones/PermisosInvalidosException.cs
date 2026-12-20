namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un rol no incluye al menos un permiso válido o referencia códigos inexistentes en el catálogo oficial.
/// </summary>
public sealed class PermisosInvalidosException : DomainException
{
    public const string CodigoError = "PERMISOS_INVALIDOS";

    public PermisosInvalidosException(string mensaje, IReadOnlyCollection<string>? codigosInvalidos = null)
        : base(CodigoError, 400, mensaje)
    {
        CodigosInvalidos = codigosInvalidos?.ToList().AsReadOnly() ?? Array.AsReadOnly(Array.Empty<string>());
    }

    public IReadOnlyCollection<string> CodigosInvalidos { get; }
}
