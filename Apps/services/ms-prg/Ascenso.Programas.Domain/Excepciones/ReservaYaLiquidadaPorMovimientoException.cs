namespace Ascenso.Programas.Domain.Excepciones;

public sealed class ReservaYaLiquidadaPorMovimientoException : DomainException
{
    public const string CodigoError = "RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO";

    public ReservaYaLiquidadaPorMovimientoException(Guid programaId, Guid reservaId)
        : base(
            CodigoError,
            409,
            $"La reserva activada '{reservaId}' del programa '{programaId}' ya fue liquidada por un movimiento terminal previo.")
    {
        ProgramaId = programaId;
        ReservaId = reservaId;
    }

    public Guid ProgramaId { get; }

    public Guid ReservaId { get; }
}
