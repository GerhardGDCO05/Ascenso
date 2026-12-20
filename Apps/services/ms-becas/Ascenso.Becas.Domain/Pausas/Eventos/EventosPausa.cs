using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Domain.Pausas.Eventos;

public sealed record class PausaBecaSolicitadaEvento : DomainEvent
{
    public PausaBecaSolicitadaEvento(Guid pausaId, Guid becaId, TipoPausa tipoPausa,
        int duracionPeriodosSolicitada, DateOnly fechaInicio, DateOnly fechaFinEstimada,
        Guid correlacionId, DateTimeOffset occurredAt)
        : base(correlacionId, occurredAt)
    {
        PausaId = pausaId;
        BecaId = becaId;
        TipoPausa = tipoPausa;
        DuracionPeriodosSolicitada = duracionPeriodosSolicitada;
        FechaInicio = fechaInicio;
        FechaFinEstimada = fechaFinEstimada;
    }

    public Guid PausaId { get; }
    public Guid BecaId { get; }
    public TipoPausa TipoPausa { get; }
    public int DuracionPeriodosSolicitada { get; }
    public DateOnly FechaInicio { get; }
    public DateOnly FechaFinEstimada { get; }
}

public sealed record class PausaBecaAprobadaEvento : DomainEvent
{
    public PausaBecaAprobadaEvento(Guid pausaId, Guid becaId, Guid suspensionId,
        DateOnly fechaRevisionObligatoria, Guid correlacionId, DateTimeOffset occurredAt)
        : base(correlacionId, occurredAt)
    {
        PausaId = pausaId;
        BecaId = becaId;
        SuspensionId = suspensionId;
        FechaRevisionObligatoria = fechaRevisionObligatoria;
    }

    public Guid PausaId { get; }
    public Guid BecaId { get; }
    public Guid SuspensionId { get; }
    public DateOnly FechaRevisionObligatoria { get; }
}

public sealed record class BecaReactivadaTrasPausaEvento : DomainEvent
{
    public BecaReactivadaTrasPausaEvento(Guid pausaId, Guid becaId, Guid suspensionId,
        Guid reporteAcademicoId, Guid evaluacionPermanenciaId,
        Guid correlacionId, DateTimeOffset occurredAt)
        : base(correlacionId, occurredAt)
    {
        PausaId = pausaId;
        BecaId = becaId;
        SuspensionId = suspensionId;
        ReporteAcademicoId = reporteAcademicoId;
        EvaluacionPermanenciaId = evaluacionPermanenciaId;
    }

    public Guid PausaId { get; }
    public Guid BecaId { get; }
    public Guid SuspensionId { get; }
    public Guid ReporteAcademicoId { get; }
    public Guid EvaluacionPermanenciaId { get; }
}
