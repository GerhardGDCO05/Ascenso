namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;

public sealed record class ActualizarPeriodoAcademicoCommand(
    Guid PeriodoAcademicoId,
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    string? Motivo,
    int Version);
