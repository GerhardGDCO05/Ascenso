namespace Ascenso.Programas.Domain.Excepciones;

public sealed class SinCupoOPresupuestoException : DomainException
{
    public const string CodigoError = "SIN_CUPO_O_PRESUPUESTO";

    public SinCupoOPresupuestoException(Guid programaId, decimal montoSolicitado, int cuposSolicitados)
        : base(
            CodigoError,
            409,
            $"El programa '{programaId}' no cuenta con {cuposSolicitados} cupo(s) ni con {montoSolicitado:0.00} USD disponibles para ejecutar la reserva (RN-PRG-03).")
    {
        ProgramaId = programaId;
        MontoSolicitado = montoSolicitado;
        CuposSolicitados = cuposSolicitados;
    }

    public Guid ProgramaId { get; }

    public decimal MontoSolicitado { get; }

    public int CuposSolicitados { get; }
}
