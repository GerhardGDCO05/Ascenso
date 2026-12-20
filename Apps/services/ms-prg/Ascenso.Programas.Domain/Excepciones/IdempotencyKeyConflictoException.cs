namespace Ascenso.Programas.Domain.Excepciones;

public sealed class IdempotencyKeyConflictoException : DomainException
{
    public const string CodigoError = "IDEMPOTENCY_KEY_CONFLICTO";

    public IdempotencyKeyConflictoException(string claveIdempotencia, string operacion)
        : base(
            CodigoError,
            409,
            $"La clave de idempotencia '{claveIdempotencia}' ya fue utilizada en la operación '{operacion}' con un payload o recurso distinto.")
    {
        ClaveIdempotencia = claveIdempotencia;
        Operacion = operacion;
    }

    public string ClaveIdempotencia { get; }

    public string Operacion { get; }
}
