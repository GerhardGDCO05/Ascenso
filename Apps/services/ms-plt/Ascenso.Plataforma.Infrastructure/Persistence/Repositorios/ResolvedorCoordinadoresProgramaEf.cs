using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Resuelve los usuarios activos con rol <c>COORDINADOR_PROGRAMA</c> asignados a un programa de becas
/// mediante consulta de solo lectura sobre <c>plataforma.usuarios</c>, <c>plataforma.asignaciones_roles</c>
/// y <c>plataforma.personas</c>.
/// </summary>
internal sealed class ResolvedorCoordinadoresProgramaEf : IResolvedorCoordinadoresPrograma
{
    private readonly PlataformaDbContext _dbContext;

    public ResolvedorCoordinadoresProgramaEf(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CoordinadorProgramaDestinatario>> ListarActivosPorProgramaAsync(
        Guid programaBecaId,
        CancellationToken ct = default)
    {
        if (programaBecaId == Guid.Empty)
        {
            return [];
        }

        var filas = await _dbContext.Usuarios
            .AsNoTracking()
            .Include(u => u.Persona)
            .Where(u => u.Estado == EstadoUsuario.Activo
                && u.Asignaciones.Any(a =>
                    a.CodigoRol == CatalogoRbacSistema.RolCoordinadorPrograma
                    && a.ProgramaBecaId == programaBecaId))
            .Select(u => new
            {
                u.Id,
                u.KeycloakSubjectId,
                Email = u.Persona.Email
            })
            .ToListAsync(ct);

        return filas
            .Select(f =>
            {
                var destinatarioId = Guid.TryParse(f.KeycloakSubjectId, out var subGuid) && subGuid != Guid.Empty
                    ? subGuid
                    : f.Id;

                return new CoordinadorProgramaDestinatario(destinatarioId, f.Email);
            })
            .GroupBy(c => c.UsuarioDestinatarioId)
            .Select(g => g.First())
            .OrderBy(c => c.UsuarioDestinatarioId)
            .ToList();
    }
}
