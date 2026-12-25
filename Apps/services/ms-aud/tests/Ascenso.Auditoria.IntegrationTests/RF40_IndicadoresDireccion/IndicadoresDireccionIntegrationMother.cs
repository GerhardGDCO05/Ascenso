using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Contratos.Auditoria;
using ContratoMsBec = Ascenso.Becas.Application.IntegracionEventos;

namespace Ascenso.Auditoria.IntegrationTests.RF40_IndicadoresDireccion;

/// <summary>
/// Object Mother de mensajes MassTransit y comandos para pruebas de integración de RF-40 (HU 40.1).
/// </summary>
internal static class IndicadoresDireccionIntegrationMother
{
    public static readonly DateTimeOffset FechaBase = new(2026, 12, 25, 16, 0, 0, TimeSpan.Zero);

    public static EventoIntegracion<HechoReportable> SobreHechoReportable(
        string tipoHecho,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid? postulanteId = null,
        Guid? becaId = null,
        decimal? monto = null,
        string? moneda = null,
        Guid? aggregateId = null,
        Guid? eventId = null,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = eventId ?? Guid.NewGuid(),
            OccurredAt = occurredAt ?? FechaBase,
            CorrelationId = Guid.NewGuid(),
            Producer = tipoHecho == "POSTULACION_RECIBIDA" ? "ms-pos" : "ms-bec",
            AggregateId = aggregateId ?? Guid.NewGuid(),
            AggregateVersion = 1,
            Payload = new HechoReportable(
                tipoHecho,
                programaBecaId,
                periodoAcademicoId,
                null,
                null,
                postulanteId,
                becaId,
                monto,
                moneda),
        };

    public static ContratoMsBec.EventoIntegracion<ContratoMsBec.HechoHistorialBecario> SobreHechoHistorialMsBec(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteId,
        string estadoNuevo,
        string tipoEntidad = "BECA",
        Guid? eventId = null,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = eventId ?? Guid.NewGuid(),
            OccurredAt = occurredAt ?? FechaBase,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ContratoMsBec.HechoHistorialBecario(
                Guid.NewGuid(),
                postulanteId,
                Guid.NewGuid(),
                becaId,
                programaBecaId,
                periodoAcademicoId,
                tipoEntidad,
                becaId,
                null,
                estadoNuevo,
                Guid.NewGuid(),
                "TRANSICION_CONTROLADA",
                false,
                null,
                estadoNuevo is "REVOCADA" or "CONCLUIDA" or "RENOVADA"),
        };

    public static ContratoMsBec.EventoIntegracion<ContratoMsBec.ReporteAcademicoEntregado> SobreReporteAcademicoMsBec(
        Guid becaId,
        Guid periodoAcademicoId,
        bool entregaTardia,
        Guid? eventId = null,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = eventId ?? Guid.NewGuid(),
            OccurredAt = occurredAt ?? FechaBase,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ContratoMsBec.ReporteAcademicoEntregado(
                Guid.NewGuid(),
                becaId,
                periodoAcademicoId,
                new DateOnly(2026, 12, 20),
                entregaTardia),
        };

    public static ContratoMsBec.EventoIntegracion<ContratoMsBec.EvaluacionPermanenciaRegistrada> SobreEvaluacionPermanenciaMsBec(
        Guid becaId,
        bool cumpleCondiciones,
        Guid? eventId = null,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = eventId ?? Guid.NewGuid(),
            OccurredAt = occurredAt ?? FechaBase,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ContratoMsBec.EvaluacionPermanenciaRegistrada(
                Guid.NewGuid(),
                Guid.NewGuid(),
                becaId,
                cumpleCondiciones,
                cumpleCondiciones ? null : "SUSPENSION"),
        };

    public static ContratoMsBec.EventoIntegracion<ContratoMsBec.ConsecuenciaPermanenciaAplicada> SobreConsecuenciaPermanenciaMsBec(
        Guid becaId,
        string consecuenciaAplicada,
        Guid? eventId = null,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = eventId ?? Guid.NewGuid(),
            OccurredAt = occurredAt ?? FechaBase,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ContratoMsBec.ConsecuenciaPermanenciaAplicada(
                Guid.NewGuid(),
                Guid.NewGuid(),
                becaId,
                consecuenciaAplicada),
        };

    public static ProyectarHechoReportableIndicadorCommand ComandoPostulacion(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteId,
        Guid? aggregateId = null,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaBase,
            aggregateId ?? Guid.NewGuid(),
            TipoHechoReporte.PostulacionRecibida,
            programaBecaId,
            periodoAcademicoId,
            PostulanteEstudianteId: postulanteId);

    public static ProyectarHechoReportableIndicadorCommand ComandoPresupuesto(
        TipoHechoReporte tipo,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        decimal monto,
        string moneda,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaBase,
            Guid.NewGuid(),
            tipo,
            programaBecaId,
            periodoAcademicoId,
            BecaId: tipo == TipoHechoReporte.PresupuestoAsignado ? null : Guid.NewGuid(),
            Monto: monto,
            Moneda: moneda);

    public static ProyectarHechoReportableIndicadorCommand ComandoBecaActivada(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid becaId,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaBase,
            becaId,
            TipoHechoReporte.BecaActivada,
            programaBecaId,
            periodoAcademicoId,
            BecaId: becaId);
}

/// <summary>
/// Reloj fijo determinista para pruebas de integración de RF-40.
/// </summary>
internal sealed class RelojFijoIntegracion(DateTimeOffset ahoraUtc) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahoraUtc;
}
