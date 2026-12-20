using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class NotificacionRepository : INotificacionRepository
{
    private readonly PlataformaDbContext _dbContext;

    public NotificacionRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task AgregarAsync(Notificacion notificacion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        await _dbContext.Notificaciones.AddAsync(notificacion, ct);
    }

    public Task<Notificacion?> ObtenerPorIdAsync(Guid notificacionId, CancellationToken ct = default)
        => _dbContext.Notificaciones.FirstOrDefaultAsync(n => n.Id == notificacionId, ct);

    public async Task<(IReadOnlyList<Notificacion> Elementos, int TotalRegistros)> ListarPorUsuarioAsync(
        Guid usuarioDestinatarioId,
        bool soloNoLeidas,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.Notificaciones
            .AsNoTracking()
            .Where(n => n.UsuarioDestinatarioId == usuarioDestinatarioId);

        if (soloNoLeidas)
        {
            consulta = consulta.Where(n => !n.Leida);
        }

        var totalRegistros = await consulta.CountAsync(ct);

        var elementos = await consulta
            .OrderByDescending(n => n.FechaCreacion)
            .ThenByDescending(n => n.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return (elementos, totalRegistros);
    }
}
