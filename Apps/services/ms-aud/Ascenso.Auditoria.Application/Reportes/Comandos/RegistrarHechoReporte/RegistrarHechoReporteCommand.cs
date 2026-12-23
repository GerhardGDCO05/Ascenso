using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;

/// <summary>
/// Hecho de reportería recibido de otro microservicio (RF-33 y RF-34).
/// </summary>
public sealed record RegistrarHechoReporteCommand(
    Guid EventoOrigenId,
    Guid CorrelacionId,
    string MicroservicioOrigen,
    TipoHechoReporte TipoHecho,
    DateTimeOffset FechaHecho,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    Guid? PostulanteEstudianteId,
    Guid? BecaId,
    decimal? Monto,
    string? Moneda,
    Guid? DonanteId = null,
    string? RangoIngresoFamiliar = null,
    decimal? PromedioAcademico = null);
