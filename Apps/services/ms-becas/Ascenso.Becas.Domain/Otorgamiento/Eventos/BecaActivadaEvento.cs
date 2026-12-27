namespace Ascenso.Becas.Domain.Otorgamiento.Eventos;

public sealed record class BecaActivadaEvento : EventoOfertaBeca
{
    public BecaActivadaEvento(
        Guid becaId,
        Guid ofertaId,
        Guid postulacionId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid correlacionId,
        DateTimeOffset occurredAt,
        Guid? postulanteEstudianteId = null)
        : base(
            becaId,
            ofertaId,
            postulacionId,
            programaBecaId,
            periodoAcademicoId,
            correlacionId,
            occurredAt)
    {
        PostulanteEstudianteId = postulanteEstudianteId == Guid.Empty
            ? null
            : postulanteEstudianteId;
    }

    public Guid? PostulanteEstudianteId { get; }
}
