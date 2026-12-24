namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCalendarioAcademicoInterno;

public sealed record ObtenerCalendarioAcademicoInternoQuery(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId);
