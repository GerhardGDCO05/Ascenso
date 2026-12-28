namespace Ascenso.Programas.Application.Programas.DTOs;

public sealed record CuentaInstitucionalInternaDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid CostoMatriculaReferenciaId,
    Guid UniversidadAliadaId,
    bool Vigente,
    string NumeroCuentaCifrado)
{
    public override string ToString() => nameof(CuentaInstitucionalInternaDto);
}
