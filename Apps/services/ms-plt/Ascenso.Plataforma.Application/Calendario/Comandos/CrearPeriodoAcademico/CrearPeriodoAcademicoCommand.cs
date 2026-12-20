namespace Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;

public sealed record class CrearPeriodoAcademicoCommand(
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin);
