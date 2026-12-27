namespace Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;

public sealed record LiberarReservaInternaCommand(
    Guid ProgramaBecaId,
    Guid ReservaId,
    string ClaveIdempotencia,
    string? Motivo,
    Guid UsuarioModificacionId,
    Guid? CorrelacionId = null);
