namespace Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;

public sealed record LiberarCupoOcupadoInternoCommand(
    Guid ProgramaBecaId,
    Guid BecaId,
    string ClaveIdempotencia,
    Guid PeriodoAcademicoId,
    string Motivo,
    Guid UsuarioAutorId,
    Guid? CorrelacionId = null,
    Guid? ReservaId = null,
    decimal? MontoPendiente = null);
