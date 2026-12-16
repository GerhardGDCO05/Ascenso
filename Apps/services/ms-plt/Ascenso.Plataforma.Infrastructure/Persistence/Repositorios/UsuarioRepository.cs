using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class UsuarioRepository : IUsuarioRepository
{
    private readonly PlataformaDbContext _dbContext;

    public UsuarioRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Usuario> Elementos, int TotalRegistros)> ListarInternosAsync(
        EstadoUsuario? estado = null,
        string? codigoRol = null,
        Guid? programaId = null,
        int pagina = 1,
        int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.Usuarios
            .AsNoTracking()
            .Include(u => u.Persona)
            .Include(u => u.Asignaciones)
            .AsQueryable();

        if (estado.HasValue)
        {
            consulta = consulta.Where(u => u.Estado == estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(codigoRol))
        {
            var rolNormalizado = Rol.NormalizarCodigo(codigoRol);
            consulta = consulta.Where(u => u.Asignaciones.Any(a => a.CodigoRol == rolNormalizado));
        }

        if (programaId.HasValue && programaId.Value != Guid.Empty)
        {
            consulta = consulta.Where(u => u.Asignaciones.Any(a => a.ProgramaBecaId == programaId.Value));
        }

        var totalRegistros = await consulta.CountAsync(ct);

        var elementos = await consulta
            .OrderBy(u => u.EmailNormalizado)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return (elementos, totalRegistros);
    }

    public Task<Usuario?> ObtenerPorIdAsync(Guid usuarioId, CancellationToken ct = default)
        => _dbContext.Usuarios
            .Include(u => u.Persona)
            .Include(u => u.Asignaciones)
            .FirstOrDefaultAsync(u => u.Id == usuarioId, ct);

    public Task<Usuario?> ObtenerPorEmailNormalizadoAsync(string emailNormalizado, CancellationToken ct = default)
        => _dbContext.Usuarios
            .Include(u => u.Persona)
            .Include(u => u.Asignaciones)
            .FirstOrDefaultAsync(u => u.EmailNormalizado == emailNormalizado, ct);

    public Task<bool> ExisteConEmailNormalizadoAsync(
        string emailNormalizado,
        Guid? excluirUsuarioId = null,
        CancellationToken ct = default)
        => _dbContext.Usuarios
            .AsNoTracking()
            .AnyAsync(
                u => u.EmailNormalizado == emailNormalizado
                    && (!excluirUsuarioId.HasValue || u.Id != excluirUsuarioId.Value),
                ct);

    public Task<int> ContarActivosConRolAsync(
        string codigoRol,
        Guid? excluirUsuarioId = null,
        CancellationToken ct = default)
    {
        var rolNormalizado = Rol.NormalizarCodigo(codigoRol);

        return _dbContext.Usuarios
            .AsNoTracking()
            .CountAsync(
                u => u.Estado == EstadoUsuario.Activo
                    && (!excluirUsuarioId.HasValue || u.Id != excluirUsuarioId.Value)
                    && u.Asignaciones.Any(a => a.CodigoRol == rolNormalizado),
                ct);
    }

    public async Task AgregarAsync(Usuario usuario, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        await _dbContext.Personas.AddAsync(usuario.Persona, ct);
        await _dbContext.Usuarios.AddAsync(usuario, ct);
    }
}
