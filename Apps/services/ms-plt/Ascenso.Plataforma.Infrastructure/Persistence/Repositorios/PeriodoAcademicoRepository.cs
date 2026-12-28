using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class PeriodoAcademicoRepository : IPeriodoAcademicoRepository
{
    private readonly PlataformaDbContext _dbContext;

    public PeriodoAcademicoRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<PeriodoAcademico?> ObtenerPorIdAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => _dbContext.PeriodosAcademicos
            .FirstOrDefaultAsync(p => p.Id == periodoAcademicoId, ct);

    public Task<PeriodoAcademico?> ObtenerPorIdSoloLecturaAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => _dbContext.PeriodosAcademicos
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == periodoAcademicoId, ct);

    public Task<PeriodoAcademico?> ObtenerActualAsync(CancellationToken ct = default)
        => _dbContext.PeriodosAcademicos
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.EsActual, ct);

    public async Task<IReadOnlyList<PeriodoAcademico>> ListarAsync(
        EstadoPeriodo? estado = null,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.PeriodosAcademicos.AsNoTracking();

        if (estado.HasValue)
        {
            consulta = consulta.Where(p => p.Estado == estado.Value);
        }

        return await consulta
            .OrderBy(p => p.OrdenSecuencia)
            .ToArrayAsync(ct);
    }

    public Task<bool> ExisteCodigoAsync(
        string codigoNormalizado,
        Guid? excluirId = null,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.PeriodosAcademicos
            .AsNoTracking()
            .Where(p => p.Codigo == codigoNormalizado);

        if (excluirId.HasValue)
        {
            consulta = consulta.Where(p => p.Id != excluirId.Value);
        }

        return consulta.AnyAsync(ct);
    }

    public Task<bool> ExisteOrdenSecuenciaAsync(
        int ordenSecuencia,
        Guid? excluirId = null,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.PeriodosAcademicos
            .AsNoTracking()
            .Where(p => p.OrdenSecuencia == ordenSecuencia);

        if (excluirId.HasValue)
        {
            consulta = consulta.Where(p => p.Id != excluirId.Value);
        }

        return consulta.AnyAsync(ct);
    }

    public async Task AgregarAsync(PeriodoAcademico periodo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        await _dbContext.PeriodosAcademicos.AddAsync(periodo, ct);
    }

    public void Eliminar(PeriodoAcademico periodo)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        _dbContext.PeriodosAcademicos.Remove(periodo);
    }
}
