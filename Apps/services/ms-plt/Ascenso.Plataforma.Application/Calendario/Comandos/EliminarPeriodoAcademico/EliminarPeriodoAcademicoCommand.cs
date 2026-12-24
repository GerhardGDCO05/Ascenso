namespace Ascenso.Plataforma.Application.Calendario.Comandos.EliminarPeriodoAcademico;

public sealed record class EliminarPeriodoAcademicoCommand(
    Guid PeriodoAcademicoId,
    int? VersionEsperada = null);
