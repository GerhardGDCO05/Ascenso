using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Repositorio EF Core para el agregado <see cref="Postulacion"/>.
/// </summary>
public sealed class PostulacionRepository : IPostulacionRepository
{
    private readonly PostulacionesDbContext _dbContext;

    public PostulacionRepository(PostulacionesDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<Postulacion?> ObtenerPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(p => p.Id == postulacionId, cancellationToken);

    public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(p => p.Id == postulacionId, cancellationToken);

    public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
        Guid postulanteId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(
                p => p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId,
                cancellationToken);

    public async Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken cancellationToken = default)
        => await _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .Where(p => p.PostulanteId == postulanteId)
            .OrderByDescending(p => p.FechaEnvio)
            .ToArrayAsync(cancellationToken);

    public async Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
        FiltroListadoPostulacionesEquipo filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var consulta =
            from postulacion in _dbContext.Postulaciones.AsNoTracking()
            join postulante in _dbContext.Postulantes.AsNoTracking()
                on postulacion.PostulanteId equals postulante.Id
            select new
            {
                postulacion.Id,
                postulacion.ConvocatoriaId,
                postulacion.ProgramaBecaId,
                postulacion.Estado,
                postulacion.CodigoPostulacion,
                postulacion.FechaEnvio,
                postulante.Nombres,
                postulante.Apellidos,
                postulante.NumeroDocumentoIdentidad,
                CorreoElectronico = postulante.DatosContacto.CorreoElectronico
            };

        if (filtro.ConvocatoriaId.HasValue)
        {
            var convocatoriaId = filtro.ConvocatoriaId.Value;
            consulta = consulta.Where(item => item.ConvocatoriaId == convocatoriaId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(item => item.Estado == estado);
        }

        if (filtro.ProgramasAutorizados is { Count: > 0 } programasAutorizados)
        {
            var programasLista = programasAutorizados.ToArray();
            consulta = consulta.Where(item => programasLista.Contains(item.ProgramaBecaId));
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var termino = filtro.Busqueda.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var patron = $"%{termino}%";
            consulta = consulta.Where(item =>
                EF.Functions.ILike(item.CodigoPostulacion, patron, "\\")
                || EF.Functions.ILike(item.Nombres, patron, "\\")
                || EF.Functions.ILike(item.Apellidos, patron, "\\")
                || EF.Functions.ILike(item.Nombres + " " + item.Apellidos, patron, "\\")
                || EF.Functions.ILike(item.NumeroDocumentoIdentidad, patron, "\\"));
        }

        var totalElementos = await consulta.CountAsync(cancellationToken);
        if (totalElementos == 0)
        {
            return new ResultadoListadoPostulacionesEquipo([], 0);
        }

        var filasPagina = await consulta
            .OrderByDescending(item => item.FechaEnvio)
            .ThenByDescending(item => item.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanioPagina)
            .Take(filtro.TamanioPagina)
            .ToArrayAsync(cancellationToken);

        var idsPagina = filasPagina.Select(fila => fila.Id).ToArray();
        var postulaciones = await _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .Where(p => idsPagina.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var elementos = new List<ItemPostulacionEquipo>(filasPagina.Length);
        foreach (var fila in filasPagina)
        {
            if (postulaciones.TryGetValue(fila.Id, out var postulacion))
            {
                elementos.Add(new ItemPostulacionEquipo(
                    postulacion,
                    fila.Nombres,
                    fila.Apellidos,
                    fila.NumeroDocumentoIdentidad,
                    fila.CorreoElectronico));
            }
        }

        return new ResultadoListadoPostulacionesEquipo(elementos, totalElementos);
    }

    public async Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
        DateTimeOffset ahoraUtc,
        CancellationToken cancellationToken = default)
    {
        var instanteUtc = ahoraUtc.ToUniversalTime();

        return await _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Where(p => p.Estado == EstadoPostulacion.EnVerificacion
                && p.Documentos.Any(d =>
                    (d.Estado == EstadoDocumentoPostulacion.Rechazado
                        || (d.Estado == EstadoDocumentoPostulacion.NoSubsanado && !d.Congelado))
                    && d.FechaLimiteCorreccion != null
                    && d.FechaLimiteCorreccion < instanteUtc))
            .OrderBy(p => p.FechaEnvio)
            .ToArrayAsync(cancellationToken);
    }

    public Task AgregarAsync(
        Postulacion postulacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(postulacion);
        return _dbContext.Postulaciones.AddAsync(postulacion, cancellationToken).AsTask();
    }
}
