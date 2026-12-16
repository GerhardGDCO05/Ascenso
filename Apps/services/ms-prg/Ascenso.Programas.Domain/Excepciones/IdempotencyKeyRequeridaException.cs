namespace Ascenso.Programas.Domain.Excepciones;

public sealed class IdempotencyKeyRequeridaException : DomainException
{
    public const string CodigoError = "IDEMPOTENCY_KEY_REQUERIDA";

    public IdempotencyKeyRequeridaException(string mensaje = "El encabezado 'Idempotency-Key' es obligatorio y no debe superar los 128 caracteres.")
        : base(CodigoError, 400, mensaje)
    {
    }
}
