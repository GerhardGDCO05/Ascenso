namespace Ascenso.Auditoria.Domain.Historial.ObjetosValor;

/// <summary>
/// Último estado conocido de una beca según el historial proyectado desde MS-BEC.
/// </summary>
public sealed record EstadoBecaVigente(
    Guid BecaId,
    Guid CadenaBecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string EstadoActual,
    DateTimeOffset FechaUltimoCambio);
