namespace Ascenso.Becas.Application.SeguimientoAcademico.Dtos;

/// <summary>Destino de una entrega universitaria, sin información personal ni financiera.</summary>
public sealed record DestinoReporteAcademicoDto(
    Guid BecaId, Guid ProgramaBecaId, Guid PeriodoAcademicoId, Guid UniversidadAliadaId);
