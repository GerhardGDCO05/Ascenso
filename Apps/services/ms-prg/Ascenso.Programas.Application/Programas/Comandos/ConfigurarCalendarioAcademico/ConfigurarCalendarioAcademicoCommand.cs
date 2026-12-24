namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarCalendarioAcademico;

public sealed record ConfigurarCalendarioAcademicoCommand(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly FechaLimiteReporteAcademico,
    DateOnly? VentanaRenovacionInicio,
    DateOnly? VentanaRenovacionFin,
    bool Activo,
    Guid UsuarioModificacionId,
    Guid? PeriodoSiguienteId = null);
