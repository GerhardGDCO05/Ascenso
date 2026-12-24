using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Consultas de solo lectura sobre <c>audit.registro_auditoria</c> (sin seguimiento de EF Core).
/// </summary>
public sealed class RegistroAuditoriaLectura : IRegistroAuditoriaLectura
{
    private readonly AuditoriaDbContext _dbContext;

    public RegistroAuditoriaLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<PaginaResultado<RegistroAuditoriaDto>> BuscarAsync(
        FiltroRegistrosAuditoria filtro,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var consulta = _dbContext.RegistrosAuditoria.AsNoTracking();

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(r => r.FechaHoraExacta >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(r => r.FechaHoraExacta <= hasta);
        }

        if (filtro.PostulanteEstudianteId is { } postulanteId)
        {
            consulta = consulta.Where(r => r.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.BecaId is { } becaId)
        {
            consulta = consulta.Where(r => r.BecaId == becaId);
        }

        if (filtro.ProgramaBecaId is { } programaId)
        {
            consulta = consulta.Where(r => r.ProgramaBecaId == programaId);
        }

        if (filtro.UsuarioAutorId is { } autorId)
        {
            consulta = consulta.Where(r => r.UsuarioAutorId == autorId);
        }

        var total = await consulta.LongCountAsync(cancellationToken);
        var registros = await consulta
            .OrderBy(r => r.Secuencia)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(cancellationToken);

        var elementos = registros.Select(r => new RegistroAuditoriaDto(
            r.Secuencia,
            r.FechaHoraExacta,
            r.MicroservicioOrigen,
            r.UsuarioAutorId,
            r.RolAutor,
            r.NombreAutor,
            r.TipoAccion.ACodigo(),
            r.EntidadAfectada,
            r.IdEntidadAfectada,
            r.EstadoAnterior,
            r.EstadoNuevo,
            r.MotivoJustificado,
            r.PostulanteEstudianteId,
            r.BecaId,
            r.ProgramaBecaId,
            r.OperacionCriticaConOtp,
            r.HashRegistro)).ToList();

        return new PaginaResultado<RegistroAuditoriaDto>(elementos, pagina, tamanoPagina, total);
    }

    public async Task<IReadOnlyList<RegistroAuditoria>> ObtenerTramoAsync(
        long desdeSecuencia,
        int cantidad,
        CancellationToken cancellationToken = default)
        => await _dbContext.RegistrosAuditoria
            .AsNoTracking()
            .Where(r => r.Secuencia >= desdeSecuencia)
            .OrderBy(r => r.Secuencia)
            .Take(cantidad)
            .ToListAsync(cancellationToken);
}
