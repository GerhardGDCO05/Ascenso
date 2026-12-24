namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPoliticaPausaInterna;

public sealed record ObtenerPoliticaPausaInternaQuery(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId);
