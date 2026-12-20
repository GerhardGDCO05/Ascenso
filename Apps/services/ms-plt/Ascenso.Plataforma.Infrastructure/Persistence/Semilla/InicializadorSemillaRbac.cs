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

        // Idempotencia evolutiva: propagar únicamente permisos recién agregados al catálogo
        // sobre roles de sistema previos, sin sobrescribir personalizaciones legítimas (HU 37.1).
        if (permisosNuevos.Length == 0)
        {
            return;
        }

        var codigosPermisosNuevos = permisosNuevos
            .Select(p => p.Codigo)
            .ToHashSet(StringComparer.Ordinal);
        var codigosRolesRecienCreados = rolesNuevos
            .Select(r => r.Codigo)
            .ToHashSet(StringComparer.Ordinal);
        var permisosPorCodigo = todosPermisosPersistidos.ToDictionary(p => p.Codigo, StringComparer.Ordinal);

        var rolesSistemaPrevios = await dbContext.Roles
            .Include(r => r.Permisos)
            .Where(r => r.EsSistema && !codigosRolesRecienCreados.Contains(r.Codigo))
            .ToListAsync(ct);

        var rolesOficialesPorCodigo = rolesOficiales.ToDictionary(r => r.Codigo, StringComparer.Ordinal);
        var huboActualizaciones = false;

        foreach (var rolExistente in rolesSistemaPrevios)
        {
            if (!rolesOficialesPorCodigo.TryGetValue(rolExistente.Codigo, out var definicionOficial))
            {
                continue;
            }

            foreach (var permisoOficial in definicionOficial.Permisos)
            {
                if (!codigosPermisosNuevos.Contains(permisoOficial.CodigoPermiso))
                {
                    continue;
                }

                if (permisosPorCodigo.TryGetValue(permisoOficial.CodigoPermiso, out var entidadPermiso)
                    && rolExistente.AsegurarPermisoSemilla(entidadPermiso, CatalogoRbacSistema.FechaSemillaUtc))
                {
                    huboActualizaciones = true;
                }
            }
        }

        if (huboActualizaciones)
        {
            await dbContext.SaveChangesAsync(ct);
        }
    }
}
