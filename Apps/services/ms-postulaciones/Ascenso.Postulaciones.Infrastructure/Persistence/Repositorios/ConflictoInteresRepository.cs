using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Implementación EF Core del repositorio de conflictos de interés (RN-POS-06).
/// </summary>
public sealed class ConflictoInteresRepository : IConflictoInteresRepository
{
    public const int TamanoMaximoPagina = 100;

    private readonly PostulacionesDbContext _contexto;

    public ConflictoInteresRepository(PostulacionesDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task AgregarAsync(
        ConflictoInteres conflicto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conflicto);
        await _contexto.ConflictosInteres.AddAsync(conflicto, cancellationToken);
    }

    public Task<ConflictoInteres?> ObtenerPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del conflicto de interés es obligatorio.",
                nameof(id));
        }

        return _contexto.ConflictosInteres
            .AsNoTracking()
            .SingleOrDefaultAsync(conflicto => conflicto.Id == id, cancellationToken);
    }

    public Task<ConflictoInteres?> ObtenerParaActualizarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del conflicto de interés es obligatorio.",
                nameof(id));
        }

        return _contexto.ConflictosInteres
            .SingleOrDefaultAsync(conflicto => conflicto.Id == id, cancellationToken);
    }

    public Task<bool> ExisteAsync(
        Guid usuarioDeclaranteId,
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        if (usuarioDeclaranteId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del usuario declarante es obligatorio.",
                nameof(usuarioDeclaranteId));
        }

        ValidarPostulacionId(postulacionId);

        return _contexto.ConflictosInteres
            .AsNoTracking()
            .AnyAsync(
                conflicto => conflicto.UsuarioDeclaranteId == usuarioDeclaranteId
                    && conflicto.PostulacionId == postulacionId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<ConflictoInteres>> ListarPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        ValidarPostulacionId(postulacionId);

        return await _contexto.ConflictosInteres
            .AsNoTracking()
            .Where(conflicto => conflicto.PostulacionId == postulacionId)
            .OrderBy(conflicto => conflicto.FechaDeclaracion)
            .ThenBy(conflicto => conflicto.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListarUsuariosConConflictoPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        ValidarPostulacionId(postulacionId);

        return await _contexto.ConflictosInteres
            .AsNoTracking()
            .Where(conflicto => conflicto.PostulacionId == postulacionId)
            .Select(conflicto => conflicto.UsuarioDeclaranteId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConflictoInteres>> ListarPendientesReemplazoPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        ValidarPostulacionId(postulacionId);

        // Tracking habilitado: RF-06 cierra los conflictos pendientes (MarcarReemplazado) en la misma transacción.
        return await _contexto.ConflictosInteres
            .Where(conflicto => conflicto.PostulacionId == postulacionId
                && conflicto.EstadoSeguimiento == EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
            .OrderBy(conflicto => conflicto.FechaDeclaracion)
            .ThenBy(conflicto => conflicto.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<PaginaResultado<ConflictoInteres>> ListarPaginadoAsync(
        Guid? convocatoriaId,
        EstadoSeguimientoConflictoInteres? estadoSeguimiento,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default)
    {
        ValidarConsultaPaginada(convocatoriaId, estadoSeguimiento, pagina, tamano);

        var consulta = _contexto.ConflictosInteres.AsNoTracking();

        if (convocatoriaId.HasValue)
        {
            var convocatoriaFiltro = convocatoriaId.Value;
            consulta = consulta.Where(conflicto => conflicto.ConvocatoriaId == convocatoriaFiltro);
        }

        if (estadoSeguimiento.HasValue)
        {
            var estadoFiltro = estadoSeguimiento.Value;
            consulta = consulta.Where(conflicto => conflicto.EstadoSeguimiento == estadoFiltro);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var items = await consulta
            .OrderBy(conflicto => conflicto.FechaDeclaracion)
            .ThenBy(conflicto => conflicto.Id)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync(cancellationToken);

        return new PaginaResultado<ConflictoInteres>(items, total);
    }

    private static void ValidarPostulacionId(Guid postulacionId)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la postulación es obligatorio.",
                nameof(postulacionId));
        }
    }

    private static void ValidarConsultaPaginada(
        Guid? convocatoriaId,
        EstadoSeguimientoConflictoInteres? estadoSeguimiento,
        int pagina,
        int tamano)
    {
        if (convocatoriaId.HasValue && convocatoriaId.Value == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la convocatoria no puede estar vacío.",
                nameof(convocatoriaId));
        }

        if (estadoSeguimiento.HasValue && !Enum.IsDefined(estadoSeguimiento.Value))
        {
            throw new ArgumentException(
                "El estado de seguimiento especificado no es válido.",
                nameof(estadoSeguimiento));
        }

        if (pagina < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pagina),
                "El número de página debe ser mayor o igual a 1.");
        }

        if (tamano is < 1 or > TamanoMaximoPagina)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tamano),
                $"El tamaño de página debe estar entre 1 y {TamanoMaximoPagina}.");
        }
    }
}
