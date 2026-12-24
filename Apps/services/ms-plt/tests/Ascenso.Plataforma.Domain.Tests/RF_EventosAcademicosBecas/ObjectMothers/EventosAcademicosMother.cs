using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas.ObjectMothers;

/// <summary>
/// Object Mother determinista para entidades y agregados de eventos académicos en pruebas de dominio.
/// </summary>
public static class EventosAcademicosMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaLimiteDefecto = new(2026, 12, 28);
    public static readonly Guid EventIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007101");
    public static readonly Guid CorrelationIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007102");
    public static readonly Guid BecaIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007103");
    public static readonly Guid PeriodoAcademicoIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007104");
    public static readonly Guid ProgramaBecaIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007105");
    public static readonly Guid UsuarioDestinatarioIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007106");
    public static readonly Guid ReporteAcademicoIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007107");
    public static readonly Guid ReferenciaPlazoIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007108");

    public static PlazoVigilado CrearPlazoReporteAcademico(
        Guid? id = null,
        Guid? referenciaId = null,
        Guid? becaId = null,
        Guid? periodoAcademicoId = null,
        Guid? programaBecaId = null,
        Guid? usuarioDestinatarioId = null,
        DateOnly? fechaLimite = null,
        DateTimeOffset? ahoraUtc = null)
        => PlazoVigilado.RegistrarReporteAcademico(
            id ?? Guid.Parse("01950000-0000-7000-8000-000000007110"),
            referenciaId ?? ReferenciaPlazoIdDefecto,
            becaId ?? BecaIdDefecto,
            periodoAcademicoId ?? PeriodoAcademicoIdDefecto,
            programaBecaId ?? ProgramaBecaIdDefecto,
            usuarioDestinatarioId ?? UsuarioDestinatarioIdDefecto,
            fechaLimite ?? FechaLimiteDefecto,
            UsuarioSistema.Id,
            ahoraUtc ?? FechaBaseUtc);

    public static Notificacion CrearNotificacionSeguimiento(
        TipoHitoNotificacion tipoHito = TipoHitoNotificacion.ReporteAcademicoEntregado,
        PrioridadNotificacion prioridad = PrioridadNotificacion.Normal,
        string entidadTipo = Notificacion.EntidadTipoReporteAcademico,
        Guid? entidadId = null)
        => Notificacion.CrearParaSeguimientoAcademico(
            Guid.Parse("01950000-0000-7000-8000-000000007120"),
            UsuarioDestinatarioIdDefecto,
            tipoHito,
            prioridad,
            "Seguimiento académico de beca",
            $"Detalle de hito para beca {BecaIdDefecto:D}.",
            "Revisar detalle en plataforma",
            null,
            entidadTipo,
            entidadId ?? ReporteAcademicoIdDefecto,
            UsuarioSistema.Id,
            FechaBaseUtc);

    public static EventoIntegracionProcesado CrearEventoProcesado(
        Guid? eventId = null,
        string tipoEvento = "ReporteAcademicoEntregado",
        Guid? correlationId = null,
        Guid? becaId = null,
        string? claveCorrelacion = null,
        DateTimeOffset? fechaProcesamientoUtc = null)
        => EventoIntegracionProcesado.Crear(
            eventId ?? EventIdDefecto,
            tipoEvento,
            correlationId ?? CorrelationIdDefecto,
            becaId ?? BecaIdDefecto,
            claveCorrelacion,
            fechaProcesamientoUtc ?? FechaBaseUtc);
}
