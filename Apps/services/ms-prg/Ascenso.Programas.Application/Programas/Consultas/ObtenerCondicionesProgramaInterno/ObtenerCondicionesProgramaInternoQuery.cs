namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCondicionesProgramaInterno;

public sealed record ObtenerCondicionesProgramaInternoQuery(
    Guid ProgramaBecaId,
    Guid CarreraId,
    Guid PeriodoAcademicoId);
