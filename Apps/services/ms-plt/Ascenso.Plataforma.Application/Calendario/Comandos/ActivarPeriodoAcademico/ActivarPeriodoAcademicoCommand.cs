namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;

public sealed record class ActivarPeriodoAcademicoCommand(
    Guid PeriodoAcademicoId,
    bool ConfirmacionExplicita,
    int VersionEntrante,
    int? VersionSaliente);
