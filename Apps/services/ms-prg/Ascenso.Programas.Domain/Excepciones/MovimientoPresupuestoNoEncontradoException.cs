namespace Ascenso.Programas.Domain.Excepciones;

public sealed class MovimientoPresupuestoNoEncontradoException : DomainException
{
    public const string CodigoError = "MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO";

    public MovimientoPresupuestoNoEncontradoException(Guid programaBecaId, string claveIdempotencia)
        : base(
            CodigoError,
            404,
            $"No se encontró un movimiento presupuestario registrado para el programa '{programaBecaId}' con la clave de idempotencia '{claveIdempotencia}'.")
    {
        ProgramaBecaId = programaBecaId;
        ClaveIdempotencia = claveIdempotencia;
    }

    public Guid ProgramaBecaId { get; }

    public string ClaveIdempotencia { get; }
}
