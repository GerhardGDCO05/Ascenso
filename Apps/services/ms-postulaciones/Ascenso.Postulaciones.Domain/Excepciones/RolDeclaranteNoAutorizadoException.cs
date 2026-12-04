namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario solicita declarar un conflicto de interés con un rol que no posee en su token.
/// </summary>
public sealed class RolDeclaranteNoAutorizadoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "ROL_DECLARANTE_NO_AUTORIZADO";

    public RolDeclaranteNoAutorizadoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El usuario autenticado no posee el rol declarante solicitado."
                : mensaje,
            403)
    {
    }
}
