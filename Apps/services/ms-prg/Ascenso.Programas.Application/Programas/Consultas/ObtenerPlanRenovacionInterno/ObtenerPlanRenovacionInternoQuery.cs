namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanRenovacionInterno;

public sealed record ObtenerPlanRenovacionInternoQuery(
    Guid ProgramaBecaId,
    Guid PeriodoSolicitadoId);
