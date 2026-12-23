namespace Ascenso.Auditoria.Domain.Historial.ObjetosValor;

/// <summary>
/// Conflicto de la regla transversal de no doble beneficio: la persona tiene más
/// de una beca activa en el mismo periodo académico (HU-28B).
/// </summary>
public sealed record AlertaDobleBeneficio(
    Guid PeriodoAcademicoId,
    IReadOnlyList<Guid> BecaIds,
    IReadOnlyList<Guid> ProgramaBecaIds);
