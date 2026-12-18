using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class ConfiguracionRecordatorioRepository : IConfiguracionRecordatorioRepository
{
    private readonly PlataformaDbContext _dbContext;

    public ConfiguracionRecordatorioRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<ConfiguracionRecordatorio?> ObtenerPorProgramaYTipoAsync(
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default)
        => _dbContext.ConfiguracionesRecordatorio
            .FirstOrDefaultAsync(
                c => c.ProgramaBecaId == programaBecaId && c.TipoPlazo == tipoPlazo,
                ct);

    public Task<ConfiguracionRecordatorio?> ObtenerSoloLecturaPorProgramaYTipoAsync(
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default)
        => _dbContext.ConfiguracionesRecordatorio
            .AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.ProgramaBecaId == programaBecaId && c.TipoPlazo == tipoPlazo,
                ct);

    public async Task<IReadOnlyList<ConfiguracionRecordatorio>> ListarPorTipoAsync(
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default)
        => await _dbContext.ConfiguracionesRecordatorio
            .AsNoTracking()
            .Where(c => c.TipoPlazo == tipoPlazo)
            .ToListAsync(ct);

    public async Task AgregarAsync(ConfiguracionRecordatorio configuracion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        await _dbContext.ConfiguracionesRecordatorio.AddAsync(configuracion, ct);
    }
}
