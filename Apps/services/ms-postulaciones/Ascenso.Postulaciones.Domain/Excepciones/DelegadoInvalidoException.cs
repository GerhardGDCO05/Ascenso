namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario propuesto como delegado no es elegible para sustituir al coordinador inhabilitado.
/// </summary>
public sealed class DelegadoInvalidoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "DELEGADO_INVALIDO";

    public DelegadoInvalidoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El usuario propuesto como delegado no es elegible para esta postulación."
                : mensaje,
            422)
    {
    }
}
