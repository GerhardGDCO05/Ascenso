namespace Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;

public sealed record DesactivarUsuarioInternoCommand(
    Guid UsuarioId,
    string? Motivo = null,
    int? VersionEsperada = null);
