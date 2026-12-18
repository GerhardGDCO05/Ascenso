using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Resuelve el correo electrónico y estado activo del evaluador buscando por <c>KeycloakSubjectId</c>
/// y, como respaldo, por <c>Usuario.Id</c>.
/// </summary>
internal sealed class ResolvedorDestinatarioCorreoEf : IResolvedorDestinatarioCorreo
{
    private readonly PlataformaDbContext _dbContext;

    public ResolvedorDestinatarioCorreoEf(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<DestinatarioCorreo?> ResolverPorUsuarioIdAsync(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty)
        {
            return null;
        }

        var sujetoTexto = usuarioId.ToString("D");

        var candidatos = await _dbContext.Usuarios
            .AsNoTracking()
            .Include(u => u.Persona)
            .Where(u => u.KeycloakSubjectId == sujetoTexto || u.Id == usuarioId)
            .Select(u => new
            {
                u.KeycloakSubjectId,
                u.Estado,
                Email = u.Persona.Email
            })
            .ToListAsync(ct);

        var elegido = candidatos.FirstOrDefault(c => string.Equals(c.KeycloakSubjectId, sujetoTexto, StringComparison.OrdinalIgnoreCase))
            ?? candidatos.FirstOrDefault();

        if (elegido is null)
        {
            return null;
        }

        return new DestinatarioCorreo(
            usuarioId,
            elegido.Email,
            elegido.Estado == EstadoUsuario.Activo);
    }
}
