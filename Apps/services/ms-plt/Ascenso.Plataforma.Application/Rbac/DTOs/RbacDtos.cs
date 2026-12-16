namespace Ascenso.Plataforma.Application.Rbac.DTOs;

public sealed record PermisoDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string Descripcion,
    string Modulo,
    bool EsSensible);

public sealed record RolResumenDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string Descripcion,
    bool EsSistema,
    bool Exige2FA,
    bool Activo,
    int Version,
    int CantidadPermisos);

public sealed record RolDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string Descripcion,
    bool EsSistema,
    bool Exige2FA,
    bool Activo,
    int Version,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion,
    IReadOnlyList<string> PermisosCodigos);
