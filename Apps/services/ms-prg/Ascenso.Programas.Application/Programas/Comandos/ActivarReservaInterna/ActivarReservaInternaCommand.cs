namespace Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;

public sealed record ActivarReservaInternaCommand(
    Guid ProgramaBecaId,
    Guid ReservaId,
    string ClaveIdempotencia,
    Guid UsuarioModificacionId,
    Guid? CorrelacionId = null);
