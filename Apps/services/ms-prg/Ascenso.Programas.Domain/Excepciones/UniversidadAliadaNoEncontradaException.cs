namespace Ascenso.Programas.Domain.Excepciones;

public sealed class UniversidadAliadaNoEncontradaException : DomainException
{
    public const string CodigoError = "UNIVERSIDAD_NO_ENCONTRADA";
    public const string CodigoErrorAliada = "UNIVERSIDAD_ALIADA_NO_ENCONTRADA";

    public UniversidadAliadaNoEncontradaException(Guid universidadId)
        : this(universidadId, CodigoError)
    {
    }

    private UniversidadAliadaNoEncontradaException(Guid universidadId, string codigoError)
        : base(
            codigoError,
            404,
            $"No se encontró la universidad aliada con identificador '{universidadId}'.")
    {
        UniversidadId = universidadId;
    }

    public Guid UniversidadId { get; }

    public static UniversidadAliadaNoEncontradaException ParaVinculoInterno(Guid universidadId)
        => new(universidadId, CodigoErrorAliada);
}
