namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CupoComprometidoInsuficienteException : DomainException
{
    public const string CodigoError = "CUPO_COMPROMETIDO_INSUFICIENTE";

    public CupoComprometidoInsuficienteException(Guid programaId, int cuposOcupados)
        : base(
            CodigoError,
            409,
            $"El programa '{programaId}' no dispone de cupos ocupados en becas activas para ejecutar la operación (cupos ocupados: {cuposOcupados}).")
    {
        ProgramaId = programaId;
        CuposOcupados = cuposOcupados;
    }

    public Guid ProgramaId { get; }

    public int CuposOcupados { get; }
}
