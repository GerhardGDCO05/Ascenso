using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class ExpedienteDestinatarioRepository : IExpedienteDestinatarioRepository
{
    private readonly PlataformaDbContext _dbContext;

    public ExpedienteDestinatarioRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<ExpedienteDestinatario?> ObtenerAsync(
        TipoExpedienteDestinatario tipoExpediente,
        Guid expedienteId,
        CancellationToken ct = default)
    {
        // Primero entidades ya rastreadas: un mismo evento puede proyectar y luego consultar el expediente.
        var local = _dbContext.ExpedientesDestinatario.Local
            .FirstOrDefault(e => e.TipoExpediente == tipoExpediente && e.ExpedienteId == expedienteId);

        return local ?? await _dbContext.ExpedientesDestinatario
            .FirstOrDefaultAsync(e => e.TipoExpediente == tipoExpediente && e.ExpedienteId == expedienteId, ct);
    }

    public async Task AgregarAsync(ExpedienteDestinatario expediente, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expediente);
        await _dbContext.ExpedientesDestinatario.AddAsync(expediente, ct);
    }
}
