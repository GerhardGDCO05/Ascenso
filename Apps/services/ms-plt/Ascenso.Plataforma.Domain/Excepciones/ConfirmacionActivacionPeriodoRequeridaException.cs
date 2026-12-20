namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// La activación manual del periodo académico requiere confirmación explícita del operador (HTTP 400).
/// </summary>
public sealed class ConfirmacionActivacionPeriodoRequeridaException : DomainException
{
    public const string CodigoError = "CONFIRMACION_ACTIVACION_REQUERIDA";

    public ConfirmacionActivacionPeriodoRequeridaException(string? mensaje = null)
        : base(
            CodigoError,
            400,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Se requiere confirmación explícita para activar manualmente el nuevo periodo académico vigente."
                : mensaje)
    {
    }
}
