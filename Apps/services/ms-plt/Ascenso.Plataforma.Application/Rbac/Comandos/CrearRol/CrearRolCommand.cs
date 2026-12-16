namespace Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;

public sealed record CrearRolCommand(
    string? Codigo,
    string Nombre,
    string? Descripcion,
    bool Exige2FA,
    IReadOnlyCollection<string> PermisosCodigos);
