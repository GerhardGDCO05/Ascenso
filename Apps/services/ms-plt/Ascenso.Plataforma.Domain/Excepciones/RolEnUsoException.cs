namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando se intenta eliminar un rol personalizado que aún posee usuarios asignados (HTTP 409).
/// </summary>
public sealed class RolEnUsoException : DomainException
{
    public const string CodigoError = "ROL_EN_USO";

    public RolEnUsoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se puede eliminar el rol porque tiene usuarios asignados."
                : mensaje)
    {
    }
}
