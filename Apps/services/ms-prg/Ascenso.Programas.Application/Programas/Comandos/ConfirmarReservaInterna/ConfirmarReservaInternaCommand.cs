namespace Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;

public sealed record ConfirmarReservaInternaCommand(
    Guid ProgramaBecaId,
    Guid ReservaId,
    string ClaveIdempotencia,
    Guid UsuarioModificacionId,
    Guid? CorrelacionId = null);
