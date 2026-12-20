namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta revisar documentos antes de que la compuerta de
/// elegibilidad automática (RF-04) haya sido aprobada o anulada por excepción (DEC-09 / RN-POS-08).
/// </summary>
public sealed class ElegibilidadPreviaRequeridaException : DomainException
{
    public const string CodigoError = "ELEGIBILIDAD_PREVIA_REQUERIDA";

    public ElegibilidadPreviaRequeridaException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La revisión documental solo puede realizarse después de que la elegibilidad automática haya sido aprobada o anulada por excepción."
                : mensaje)
    {
    }
}
