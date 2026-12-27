namespace Ascenso.Programas.Domain.Excepciones;

public sealed class ReservaPresupuestariaExpiradaException : DomainException
{
    public const string CodigoError = "RESERVA_EXPIRADA";

    public ReservaPresupuestariaExpiradaException(
        Guid reservaId,
        DateTimeOffset expiraEn,
        DateTimeOffset fechaIntento)
        : base(
            CodigoError,
            409,
            $"La reserva '{reservaId}' venció en '{expiraEn:O}' y no puede confirmarse en '{fechaIntento:O}'.")
    {
        ReservaId = reservaId;
        ExpiraEn = expiraEn;
        FechaIntento = fechaIntento;
    }

    public Guid ReservaId { get; }

    public DateTimeOffset ExpiraEn { get; }

    public DateTimeOffset FechaIntento { get; }
}
