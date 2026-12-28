namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCuentaInstitucionalInterna;

public sealed record ObtenerCuentaInstitucionalInternaQuery(
    Guid ProgramaBecaId, Guid PeriodoAcademicoId, Guid CostoMatriculaReferenciaId);
