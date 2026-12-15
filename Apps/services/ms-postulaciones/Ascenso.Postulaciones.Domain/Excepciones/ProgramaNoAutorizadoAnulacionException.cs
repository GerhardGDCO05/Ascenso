namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un coordinador intenta anular la elegibilidad de una postulación
/// perteneciente a un programa fuera de su alcance asignado (RF-37 / HU 4.3).
/// </summary>
public sealed class ProgramaNoAutorizadoAnulacionException : ExcepcionReglaNegocio
{
    public const string CodigoError = "PROGRAMA_NO_AUTORIZADO";

    public ProgramaNoAutorizadoAnulacionException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El coordinador autenticado no tiene alcance autorizado sobre el programa de esta postulación."
                : mensaje,
            403)
    {
    }
}
