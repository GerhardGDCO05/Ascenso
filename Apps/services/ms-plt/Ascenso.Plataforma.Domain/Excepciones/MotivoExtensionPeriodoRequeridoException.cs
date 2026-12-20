namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Falta el motivo obligatorio al modificar un periodo académico vigente (HTTP 400).
/// </summary>
public sealed class MotivoExtensionPeriodoRequeridoException : DomainException
{
    public const string CodigoError = "MOTIVO_EXTENSION_REQUERIDO";

    public MotivoExtensionPeriodoRequeridoException(string? mensaje = null)
        : base(
            CodigoError,
            400,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Debe proporcionar un motivo obligatorio al modificar un periodo académico vigente."
                : mensaje)
    {
    }
}
