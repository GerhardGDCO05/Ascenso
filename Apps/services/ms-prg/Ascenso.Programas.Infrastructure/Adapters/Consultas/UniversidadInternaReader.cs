using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Adapters.Consultas;

/// <summary>
/// Lector EF Core optimizado (<c>AsNoTracking</c>) para los contratos internos de universidades aliadas.
/// </summary>
public sealed class UniversidadInternaReader : IUniversidadInternaReader
{
    private readonly ProgramasDbContext _contexto;

    public UniversidadInternaReader(ProgramasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<IReadOnlyList<UniversidadAliada>> ObtenerActivasConConveniosYCarrerasAsync(
        CancellationToken cancellationToken = default)
        => await _contexto.UniversidadesAliadas
            .AsNoTracking()
            .Include(universidad => universidad.Convenios)
            .Include(universidad => universidad.Carreras)
            .Where(universidad => universidad.Estado == EstadoUniversidad.Activa)
            .OrderBy(universidad => universidad.Nombre)
            .ThenBy(universidad => universidad.Id)
            .ToListAsync(cancellationToken);

    public Task<UniversidadAliada?> ObtenerPorIdConConveniosYCarrerasAsync(
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default)
        => _contexto.UniversidadesAliadas
            .AsNoTracking()
            .Include(universidad => universidad.Convenios)
            .Include(universidad => universidad.Carreras)
            .SingleOrDefaultAsync(universidad => universidad.Id == universidadAliadaId, cancellationToken);
}
