using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador PostgreSQL de escritura para las proyecciones de indicadores de Dirección (RF-40).
/// Garantiza idempotencia atómica por <c>eventId</c> (<c>ON CONFLICT DO NOTHING</c>) y serialización
/// de upserts mediante <c>pg_advisory_xact_lock</c> dentro de la transacción de <see cref="UnitOfWork"/>.
/// </summary>
public sealed class IndicadoresDireccionRepository : IIndicadoresDireccionRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public IndicadoresDireccionRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<bool> IntentarRegistrarEventoProcesadoAsync(
        EventoProcesadoIndicador evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var filas = await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO audit.evento_procesado_indicador (evento_origen_id, tipo_evento, fecha_procesamiento_utc)
            VALUES ({evento.EventoOrigenId}, {evento.TipoEvento}, {evento.FechaProcesamientoUtc})
            ON CONFLICT (evento_origen_id) DO NOTHING
            """,
            cancellationToken);

        return filas > 0;
    }

    public async Task AdquirirBloqueoIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var clave = $"indicador_direccion:{programaBecaId:N}:{periodoAcademicoId:N}";
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({clave}, 0))",
            cancellationToken);
    }

    public Task<IndicadorDireccion?> ObtenerIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
        => _dbContext.IndicadoresDireccion
            .FirstOrDefaultAsync(
                i => i.ProgramaBecaId == programaBecaId && i.PeriodoAcademicoId == periodoAcademicoId,
                cancellationToken);

    public async Task AgregarIndicadorAsync(
        IndicadorDireccion indicador,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(indicador);
        await _dbContext.IndicadoresDireccion.AddAsync(indicador, cancellationToken);
    }

    public Task<IndicadorDireccionPresupuesto?> ObtenerPresupuestoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string moneda,
        CancellationToken cancellationToken = default)
        => _dbContext.IndicadoresDireccionPresupuesto
            .FirstOrDefaultAsync(
                p => p.ProgramaBecaId == programaBecaId
                    && p.PeriodoAcademicoId == periodoAcademicoId
                    && p.Moneda == moneda,
                cancellationToken);

    public async Task AgregarPresupuestoAsync(
        IndicadorDireccionPresupuesto presupuesto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presupuesto);
        await _dbContext.IndicadoresDireccionPresupuesto.AddAsync(presupuesto, cancellationToken);
    }

    public Task<EstadoBecaIndicador?> ObtenerEstadoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
        => _dbContext.EstadosBecaIndicador
            .FirstOrDefaultAsync(e => e.BecaId == becaId, cancellationToken);

    public async Task AgregarEstadoBecaAsync(
        EstadoBecaIndicador estadoBeca,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(estadoBeca);
        await _dbContext.EstadosBecaIndicador.AddAsync(estadoBeca, cancellationToken);
    }

    public Task<EstadoPostulacionIndicador?> ObtenerEstadoPostulacionAsync(
        Guid clavePostulacion,
        CancellationToken cancellationToken = default)
        => _dbContext.EstadosPostulacionIndicador
            .FirstOrDefaultAsync(e => e.ClavePostulacion == clavePostulacion, cancellationToken);

    public async Task AgregarEstadoPostulacionAsync(
        EstadoPostulacionIndicador estadoPostulacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(estadoPostulacion);
        await _dbContext.EstadosPostulacionIndicador.AddAsync(estadoPostulacion, cancellationToken);
    }
}
