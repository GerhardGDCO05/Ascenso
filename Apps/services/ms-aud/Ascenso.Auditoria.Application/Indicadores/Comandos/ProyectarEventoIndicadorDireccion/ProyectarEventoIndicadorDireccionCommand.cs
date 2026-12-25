using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;

/// <summary>
/// Comando base para proyectar un evento de negocio en los indicadores de Dirección (RF-40).
/// </summary>
public abstract record ProyectarEventoIndicadorDireccionCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc);

/// <summary>
/// Proyección de un <c>HechoReportable</c> hacia los indicadores de Dirección.
/// </summary>
public sealed record ProyectarHechoReportableIndicadorCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc,
    Guid AggregateId,
    TipoHechoReporte TipoHecho,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid? PostulanteEstudianteId = null,
    Guid? BecaId = null,
    decimal? Monto = null,
    string? Moneda = null)
    : ProyectarEventoIndicadorDireccionCommand(EventoOrigenId, FechaEventoUtc);

/// <summary>
/// Proyección de un <c>HechoHistorialBecario</c> de MS-BEC hacia los indicadores de Dirección.
/// </summary>
public sealed record ProyectarHechoHistorialBecaIndicadorCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc,
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid PostulanteEstudianteId,
    string TipoEntidad,
    string EstadoNuevo)
    : ProyectarEventoIndicadorDireccionCommand(EventoOrigenId, FechaEventoUtc);

/// <summary>
/// Proyección de <c>ReporteAcademicoEntregado</c> de MS-BEC hacia riesgo de incumplimiento.
/// </summary>
public sealed record ProyectarReporteAcademicoIndicadorCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc,
    Guid BecaId,
    Guid? PeriodoAcademicoId,
    bool EntregaTardia)
    : ProyectarEventoIndicadorDireccionCommand(EventoOrigenId, FechaEventoUtc);

/// <summary>
/// Proyección de <c>EvaluacionPermanenciaRegistrada</c> de MS-BEC hacia riesgo de incumplimiento.
/// </summary>
public sealed record ProyectarEvaluacionPermanenciaIndicadorCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc,
    Guid BecaId,
    bool CumpleCondiciones)
    : ProyectarEventoIndicadorDireccionCommand(EventoOrigenId, FechaEventoUtc);

/// <summary>
/// Proyección de <c>ConsecuenciaPermanenciaAplicada</c> de MS-BEC hacia riesgo de incumplimiento.
/// </summary>
public sealed record ProyectarConsecuenciaPermanenciaIndicadorCommand(
    Guid EventoOrigenId,
    DateTimeOffset FechaEventoUtc,
    Guid BecaId,
    string ConsecuenciaAplicada)
    : ProyectarEventoIndicadorDireccionCommand(EventoOrigenId, FechaEventoUtc);
