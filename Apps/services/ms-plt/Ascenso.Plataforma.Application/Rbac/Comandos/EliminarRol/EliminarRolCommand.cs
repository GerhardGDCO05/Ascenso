namespace Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;

public sealed record EliminarRolCommand(Guid RolId, int? VersionEsperada = null);
