namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadRenovacionInterna;

public sealed record ObtenerDisponibilidadRenovacionInternaQuery(
    Guid ProgramaBecaId,
    Guid PeriodoSolicitadoId,
    decimal MontoSolicitado,
    decimal? SaldoAnterior = null);
