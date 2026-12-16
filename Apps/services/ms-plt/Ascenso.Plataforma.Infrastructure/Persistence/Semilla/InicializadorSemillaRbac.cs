using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Semilla;

/// <summary>
/// Siembra idempotente del catálogo oficial de permisos atómicos y los 9 roles base de sistema.
/// </summary>
public static class InicializadorSemillaRbac
{
    public static async Task SembrarAsync(PlataformaDbContext dbContext, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var permisosOficiales = CatalogoRbacSistema.CrearPermisosSemilla();
        var codigosPermisosExistentes = await dbContext.Permisos
            .AsNoTracking()
            .Select(p => p.Codigo)
            .ToHashSetAsync(StringComparer.Ordinal, ct);

        var permisosNuevos = permisosOficiales
            .Where(p => !codigosPermisosExistentes.Contains(p.Codigo))
            .ToArray();

        if (permisosNuevos.Length > 0)
        {
            await dbContext.Permisos.AddRangeAsync(permisosNuevos, ct);
            await dbContext.SaveChangesAsync(ct);
        }

        var todosPermisosPersistidos = await dbContext.Permisos
            .ToListAsync(ct);

        var rolesOficiales = CatalogoRbacSistema.CrearRolesSemilla(todosPermisosPersistidos);
        var codigosRolesExistentes = await dbContext.Roles
            .AsNoTracking()
            .Select(r => r.Codigo)
            .ToHashSetAsync(StringComparer.Ordinal, ct);

        var rolesNuevos = rolesOficiales
            .Where(r => !codigosRolesExistentes.Contains(r.Codigo))
            .ToArray();

        if (rolesNuevos.Length > 0)
        {
            await dbContext.Roles.AddRangeAsync(rolesNuevos, ct);
            await dbContext.SaveChangesAsync(ct);
        }
    }
}
