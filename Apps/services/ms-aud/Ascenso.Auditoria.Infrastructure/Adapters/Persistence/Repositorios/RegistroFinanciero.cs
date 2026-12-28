using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Reportes.Financiero;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

public sealed class RegistroFinanciero(AuditoriaDbContext db, FabricaContextoReportes fabrica) : IRegistroFinanciero
{
    public async Task RegistrarAsync(CorteFinanciero corte, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(corte);
        var entrada = db.Add(corte);
        try
        {
            await db.SaveChangesAsync(cancelacion).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Solo un evento idéntico es una reentrega. Una colisión de versión exige revisión.
            entrada.State = EntityState.Detached;
            var original = await db.Set<CorteFinanciero>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.EventoId == corte.EventoId, cancelacion).ConfigureAwait(false);
            if (original != corte)
            {
                throw;
            }
        }
        finally
        {
            entrada.State = EntityState.Detached;
        }
    }

    public async Task<ReporteFinancieroPrograma?> ConsultarAsync(Guid programaId, CancellationToken cancelacion)
    {
        await using var lectura = fabrica.Crear();
        var cortes = lectura.Set<CorteFinanciero>();
        // Una sola sentencia garantiza el mismo corte de lectura para el saldo y las liberaciones.
        return await cortes.Where(x => x.ProgramaBecaId == programaId)
            .OrderByDescending(x => x.Version)
            .Select(x => new ReporteFinancieroPrograma(x, cortes.Where(r => r.ProgramaBecaId == x.ProgramaBecaId
                && r.PeriodoAcademicoId == x.PeriodoAcademicoId && r.Moneda == x.Moneda
                && r.TipoOperacion == "REVOCACION").Sum(r => r.Monto)))
            .FirstOrDefaultAsync(cancelacion).ConfigureAwait(false);
    }

    public async Task GuardarExportacionAsync(ExportacionFinanciera exportacion, CancellationToken cancelacion)
    {
        db.Add(exportacion);
        await db.SaveChangesAsync(cancelacion).ConfigureAwait(false);
    }
}
