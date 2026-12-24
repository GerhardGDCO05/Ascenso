namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;

public sealed record ObtenerPlanDesembolsosInternoQuery(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId);
