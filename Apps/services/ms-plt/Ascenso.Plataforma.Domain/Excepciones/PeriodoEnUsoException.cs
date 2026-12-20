namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se intentó eliminar físicamente un periodo académico vigente, finalizado o referenciado (HTTP 409).
/// </summary>
public sealed class PeriodoEnUsoException : DomainException
{
    public const string CodigoError = "PERIODO_EN_USO";

    public PeriodoEnUsoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se puede eliminar un periodo académico vigente, finalizado o con registros asociados."
                : mensaje)
    {
    }
}
