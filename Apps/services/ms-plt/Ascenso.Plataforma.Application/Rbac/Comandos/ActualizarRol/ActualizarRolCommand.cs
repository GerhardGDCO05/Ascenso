namespace Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;

public sealed record ActualizarRolCommand(
    Guid RolId,
    string Nombre,
    string? Descripcion,
    bool Exige2FA,
    IReadOnlyCollection<string> PermisosCodigos,
    int? VersionEsperada = null);
