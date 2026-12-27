namespace Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;

public sealed record ReservarPresupuestoInternoCommand(
    Guid ProgramaBecaId,
    string ClaveIdempotencia,
    string ReferenciaTipo,
    Guid ReferenciaId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    int Cupos,
    Guid UsuarioAutorId,
    Guid? CorrelacionId = null);
