namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CupoSuspendidoInsuficienteException : DomainException
{
    public const string CodigoError = "CUPO_SUSPENDIDO_INSUFICIENTE";

    public CupoSuspendidoInsuficienteException(Guid programaId, int cuposSuspendidos)
        : base(
            CodigoError,
            409,
            $"El programa '{programaId}' no dispone de cupos en becas suspendidas para ejecutar la operación (cupos suspendidos: {cuposSuspendidos}).")
    {
        ProgramaId = programaId;
        CuposSuspendidos = cuposSuspendidos;
    }

    public Guid ProgramaId { get; }

    public int CuposSuspendidos { get; }
}
