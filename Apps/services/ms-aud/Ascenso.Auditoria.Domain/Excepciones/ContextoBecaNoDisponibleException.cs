namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Llegó un hito de una beca que todavía no tiene ningún hecho en el historial, así que
/// no se conoce a qué becario, cadena, programa y periodo pertenece. Es transitoria:
/// los eventos pueden llegar fuera de orden y el consumidor reintenta la entrega.
/// </summary>
public sealed class ContextoBecaNoDisponibleException : DomainException
{
    public const string CodigoError = "CONTEXTO_BECA_NO_DISPONIBLE";

    public ContextoBecaNoDisponibleException(Guid becaId)
        : base(CodigoError, 409, $"La beca {becaId} aún no tiene hechos en el historial.")
    {
        BecaId = becaId;
    }

    public Guid BecaId { get; }
}
