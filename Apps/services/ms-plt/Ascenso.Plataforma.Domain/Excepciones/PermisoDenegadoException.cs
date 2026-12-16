namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario autenticado no posee el permiso granular requerido (HTTP 403).
/// </summary>
public sealed class PermisoDenegadoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "PERMISO_DENEGADO";

    public PermisoDenegadoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No cuenta con los permisos necesarios para ejecutar esta operación."
                : mensaje,
            403)
    {
    }
}
