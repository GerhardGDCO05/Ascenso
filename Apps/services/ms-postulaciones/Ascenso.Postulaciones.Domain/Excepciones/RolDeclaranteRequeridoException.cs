namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario con roles duales no especifica el rol declarante del conflicto de interés.
/// </summary>
public sealed class RolDeclaranteRequeridoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "ROL_DECLARANTE_REQUERIDO";

    public RolDeclaranteRequeridoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Debe especificar el rol declarante porque posee múltiples roles habilitados."
                : mensaje,
            422)
    {
    }
}
