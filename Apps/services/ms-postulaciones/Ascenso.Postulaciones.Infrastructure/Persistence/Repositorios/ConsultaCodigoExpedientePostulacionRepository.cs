using Ascenso.Postulaciones.Application.IntegracionEventos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Consulta ligera de solo lectura (<c>AsNoTracking</c>) para resolver el código de expediente
/// de una postulación con respaldo determinista al GUID canónico (36 caracteres ≤ 40).
/// </summary>
public sealed class ConsultaCodigoExpedientePostulacionRepository : IConsultaCodigoExpedientePostulacion
{
    private readonly PostulacionesDbContext _dbContext;

    public ConsultaCodigoExpedientePostulacionRepository(PostulacionesDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<string> ObtenerCodigoOAlternativoAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la postulación es obligatorio.", nameof(postulacionId));
        }

        var codigo = await _dbContext.Postulaciones
            .AsNoTracking()
            .Where(postulacion => postulacion.Id == postulacionId)
            .Select(postulacion => postulacion.CodigoPostulacion)
            .FirstOrDefaultAsync(cancellationToken);

        return EvaluadoresAsignadosAPostulacionPayload.NormalizarCodigoExpediente(codigo, postulacionId);
    }
}
