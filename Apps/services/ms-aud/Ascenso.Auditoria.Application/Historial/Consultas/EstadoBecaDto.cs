namespace Ascenso.Auditoria.Application.Historial.Consultas;

/// <summary>
/// Beca de una persona con su último estado conocido (HU-28B).
/// </summary>
public sealed record EstadoBecaDto(
    Guid PostulanteEstudianteId,
    Guid BecaId,
    Guid CadenaBecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string EstadoActual,
    DateTimeOffset FechaUltimoCambio);
