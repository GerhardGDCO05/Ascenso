using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de las constancias de consulta. Solo agrega.
/// </summary>
public sealed class RegistroAccesoConsultaRepository : IRegistroAccesoConsultaRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public RegistroAccesoConsultaRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AgregarAsync(RegistroAccesoConsulta registro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(registro);

        await _dbContext.RegistrosAccesoConsulta.AddAsync(registro, cancellationToken);
    }
}
