namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando la postulación o beca referenciada al crear una consulta no existe (HTTP 404).
/// </summary>
public sealed class ReferenciaConsultaNoEncontradaException : DomainException
{
    public const string CodigoError = "REFERENCIA_CONSULTA_NO_ENCONTRADA";

    public ReferenciaConsultaNoEncontradaException(string tipoReferencia, Guid referenciaId)
        : base(
            CodigoError,
            404,
            $"No se encontró la referencia de tipo '{tipoReferencia}' con identificador '{referenciaId}'.")
    {
        TipoReferencia = tipoReferencia;
        ReferenciaId = referenciaId;
    }

    public string TipoReferencia { get; }

    public Guid ReferenciaId { get; }
}
