using Ascenso.Auditoria.Application.Comun;

namespace Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;

/// <summary>
/// Ficha completa de una persona para la Fundación (HU-28B): todas sus becas en
/// cualquier programa y periodo, sus hechos y las alertas de doble beneficio.
/// </summary>
public sealed record FichaHistorialDto(
    Guid PostulanteEstudianteId,
    IReadOnlyList<EstadoBecaDto> Becas,
    PaginaResultado<HechoHistorialDto> Hechos,
    IReadOnlyList<AlertaDobleBeneficioDto> AlertasDobleBeneficio)
{
    public bool TieneConflictoDobleBeneficio => AlertasDobleBeneficio.Count > 0;
}

/// <summary>
/// Periodo en el que la persona tiene más de una beca activa.
/// </summary>
public sealed record AlertaDobleBeneficioDto(
    Guid PeriodoAcademicoId,
    IReadOnlyList<Guid> BecaIds,
    IReadOnlyList<Guid> ProgramaBecaIds);
