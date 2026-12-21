namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// No existe una exportación con el código de verificación indicado (HU-33B).
/// </summary>
public sealed class ExportacionNoEncontradaException : DomainException
{
    public const string CodigoError = "EXPORTACION_NO_ENCONTRADA";

    public ExportacionNoEncontradaException(Guid exportacionId)
        : base(CodigoError, 404, $"No existe la exportación {exportacionId}.")
    {
    }
}
