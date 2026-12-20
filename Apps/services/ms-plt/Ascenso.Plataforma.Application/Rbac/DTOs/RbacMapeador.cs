using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;

namespace Ascenso.Plataforma.Application.Rbac.DTOs;

internal static class RbacMapeador
{
    public static PermisoDto MapearPermiso(Permiso permiso)
    {
        ArgumentNullException.ThrowIfNull(permiso);

        return new PermisoDto(
            permiso.Id,
            permiso.Codigo,
            permiso.Nombre,
            permiso.Descripcion,
            permiso.Modulo,
            permiso.EsSensible);
    }

    public static RolResumenDto MapearRolResumen(Rol rol)
    {
        ArgumentNullException.ThrowIfNull(rol);

        return new RolResumenDto(
            rol.Id,
            rol.Codigo,
            rol.Nombre,
            rol.Descripcion,
            rol.EsSistema,
            rol.Exige2FA,
            rol.Activo,
            rol.Version,
            rol.Permisos.Count);
    }

    public static RolDto MapearRol(Rol rol)
    {
        ArgumentNullException.ThrowIfNull(rol);

        var codigosPermisos = rol.Permisos
            .Select(p => p.CodigoPermiso)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        return new RolDto(
            rol.Id,
            rol.Codigo,
            rol.Nombre,
            rol.Descripcion,
            rol.EsSistema,
            rol.Exige2FA,
            rol.Activo,
            rol.Version,
            rol.FechaCreacion,
            rol.FechaUltimaModificacion,
            codigosPermisos);
    }
}
