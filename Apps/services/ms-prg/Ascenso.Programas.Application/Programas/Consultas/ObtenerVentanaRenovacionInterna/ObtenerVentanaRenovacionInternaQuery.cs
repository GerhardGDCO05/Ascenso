namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerVentanaRenovacionInterna;

public sealed record ObtenerVentanaRenovacionInternaQuery(
    Guid ProgramaBecaId,
    Guid PeriodoSolicitadoId);
