namespace Ascenso.Programas.Domain.Excepciones;

public sealed class BecaYaLiquidadaException : DomainException
{
    public const string CodigoError = "BECA_YA_LIQUIDADA";

    public BecaYaLiquidadaException(Guid programaId, Guid becaId)
        : base(
            CodigoError,
            409,
            $"La beca '{becaId}' ya registra un cierre terminal previo en el programa '{programaId}'.")
    {
        ProgramaId = programaId;
        BecaId = becaId;
    }

    public Guid ProgramaId { get; }

    public Guid BecaId { get; }
}
