namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta modificar un borrador que ya fue enviado o descartado.
/// </summary>
public sealed class BorradorNoEditableException : DomainException
{
    public const string CodigoError = "BORRADOR_NO_EDITABLE";

    public BorradorNoEditableException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El borrador de postulación ya no se encuentra en progreso y no puede modificarse."
                : mensaje)
    {
    }
}
