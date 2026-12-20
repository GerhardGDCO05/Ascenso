namespace Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;

public sealed record ActivarUsuarioInternoCommand(
    Guid UsuarioId,
    int? VersionEsperada = null);
