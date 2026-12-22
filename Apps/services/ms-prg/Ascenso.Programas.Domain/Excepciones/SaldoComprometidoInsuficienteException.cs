namespace Ascenso.Programas.Domain.Excepciones;

public sealed class SaldoComprometidoInsuficienteException : DomainException
{
    public const string CodigoError = "SALDO_COMPROMETIDO_INSUFICIENTE";

    public SaldoComprometidoInsuficienteException(Guid programaId, decimal montoSolicitado, decimal saldoDisponible)
        : base(
            CodigoError,
            409,
            $"El programa '{programaId}' no dispone de {montoSolicitado:0.00} USD en saldo comprometido de becas activas (disponible: {saldoDisponible:0.00} USD).")
    {
        ProgramaId = programaId;
        MontoSolicitado = montoSolicitado;
        SaldoDisponible = saldoDisponible;
    }

    public Guid ProgramaId { get; }

    public decimal MontoSolicitado { get; }

    public decimal SaldoDisponible { get; }
}
