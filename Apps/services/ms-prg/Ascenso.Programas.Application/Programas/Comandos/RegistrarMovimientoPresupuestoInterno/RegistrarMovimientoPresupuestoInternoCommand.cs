namespace Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;

public sealed record RegistrarMovimientoPresupuestoInternoCommand(
    Guid ProgramaBecaId,
    string ClaveIdempotencia,
    Guid BecaId,
    Guid PeriodoAcademicoId,
    Guid ReferenciaId,
    string TipoMovimiento,
    decimal Monto,
    Guid UsuarioAutorId,
    Guid? CorrelacionId = null,
    Guid? ReservaId = null);
