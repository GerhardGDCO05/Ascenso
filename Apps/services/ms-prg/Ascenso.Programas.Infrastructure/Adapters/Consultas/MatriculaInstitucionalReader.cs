using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Adapters.Consultas;

public sealed class MatriculaInstitucionalReader(ProgramasDbContext contexto) : IMatriculaInstitucionalReader
{
    public Task<Guid?> ObtenerCarreraAsync(Guid costoMatriculaReferenciaId, CancellationToken cancellationToken)
        => contexto.CostosMatriculaReferencia.AsNoTracking()
            .Where(costo => costo.Id == costoMatriculaReferenciaId)
            .Select(costo => (Guid?)costo.CarreraElegibleId)
            .SingleOrDefaultAsync(cancellationToken);
}
