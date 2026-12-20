using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class ConsultaRepository : IConsultaRepository
{
    private readonly PlataformaDbContext _dbContext;

    public ConsultaRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<Consulta?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => _dbContext.Consultas
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Consulta?> ObtenerPorIdConMensajesAsync(
        Guid id,
        int limiteMensajes,
        CancellationToken ct = default)
        => _dbContext.Consultas
            .Include(c => c.Mensajes
                .OrderBy(m => m.FechaEnvio)
                .ThenBy(m => m.Id)
                .Take(limiteMensajes))
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarPorSolicitanteAsync(
        Guid usuarioSolicitanteId,
        EstadoConsulta? estado,
        TipoReferenciaConsulta? tipoReferencia,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.Consultas
            .AsNoTracking()
            .Where(c => c.UsuarioSolicitanteId == usuarioSolicitanteId);

        if (estado.HasValue)
        {
            consulta = consulta.Where(c => c.Estado == estado.Value);
        }

        if (tipoReferencia.HasValue)
        {
            consulta = consulta.Where(c => c.TipoReferencia == tipoReferencia.Value);
        }

        var total = await consulta.CountAsync(ct);

        var elementos = await consulta
            .OrderByDescending(c => c.FechaUltimoMensaje)
            .ThenByDescending(c => c.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToArrayAsync(ct);

        return (elementos, total);
    }

    public async Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarBandejaEquipoAsync(
        IReadOnlyCollection<TipoReferenciaConsulta> tiposPermitidos,
        IReadOnlyCollection<Guid>? programaIdsPermitidos,
        EstadoConsulta? estado,
        Guid? programaIdFiltro,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tiposPermitidos);

        if (tiposPermitidos.Count == 0
            || (programaIdsPermitidos is not null && programaIdsPermitidos.Count == 0))
        {
            return ([], 0);
        }

        var tiposArray = tiposPermitidos.Distinct().ToArray();
        var consulta = _dbContext.Consultas
            .AsNoTracking()
            .Where(c => tiposArray.Contains(c.TipoReferencia));

        if (programaIdsPermitidos is not null)
        {
            var programasArray = programaIdsPermitidos.Distinct().ToArray();
            consulta = consulta.Where(c => programasArray.Contains(c.ProgramaId));
        }

        if (estado.HasValue)
        {
            consulta = consulta.Where(c => c.Estado == estado.Value);
        }

        if (programaIdFiltro.HasValue)
        {
            consulta = consulta.Where(c => c.ProgramaId == programaIdFiltro.Value);
        }

        var total = await consulta.CountAsync(ct);

        var elementos = await consulta
            .OrderByDescending(c => c.FechaUltimoMensaje)
            .ThenByDescending(c => c.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToArrayAsync(ct);

        return (elementos, total);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresSolicitantesAsync(
        IReadOnlyCollection<Guid> usuarioIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(usuarioIds);

        var idsValidos = usuarioIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (idsValidos.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var sujetosTexto = idsValidos
            .Select(id => id.ToString("D"))
            .ToArray();

        var registros = await _dbContext.Usuarios
            .AsNoTracking()
            .Include(u => u.Persona)
            .Where(u => idsValidos.Contains(u.Id)
                || (u.KeycloakSubjectId != null && sujetosTexto.Contains(u.KeycloakSubjectId)))
            .Select(u => new
            {
                u.Id,
                u.KeycloakSubjectId,
                u.Persona.Nombres,
                u.Persona.Apellidos
            })
            .ToListAsync(ct);

        var resultado = new Dictionary<Guid, string>(idsValidos.Length);

        foreach (var usuarioId in idsValidos)
        {
            var sujeto = usuarioId.ToString("D");
            var elegido = registros.FirstOrDefault(r => string.Equals(r.KeycloakSubjectId, sujeto, StringComparison.OrdinalIgnoreCase))
                ?? registros.FirstOrDefault(r => r.Id == usuarioId);

            if (elegido is not null)
            {
                var nombreCompleto = $"{elegido.Nombres} {elegido.Apellidos}".Trim();
                if (!string.IsNullOrWhiteSpace(nombreCompleto))
                {
                    resultado[usuarioId] = nombreCompleto;
                }
            }
        }

        return resultado;
    }

    public async Task<IReadOnlyList<MensajeConsulta>> ObtenerMensajesSincronizacionAsync(
        Guid consultaId,
        DateTimeOffset? despuesDeFechaUtc,
        Guid? despuesDeMensajeId,
        int limite,
        CancellationToken ct = default)
    {
        var consulta = _dbContext.MensajesConsulta
            .AsNoTracking()
            .Where(m => m.ConsultaId == consultaId);

        if (despuesDeMensajeId.HasValue && despuesDeMensajeId.Value != Guid.Empty)
        {
            var pivote = await _dbContext.MensajesConsulta
                .AsNoTracking()
                .Where(m => m.ConsultaId == consultaId && m.Id == despuesDeMensajeId.Value)
                .Select(m => new { m.FechaEnvio, m.Id })
                .FirstOrDefaultAsync(ct);

            if (pivote is null)
            {
                return [];
            }

            consulta = consulta.Where(m =>
                m.FechaEnvio > pivote.FechaEnvio
                || (m.FechaEnvio == pivote.FechaEnvio && m.Id.CompareTo(pivote.Id) > 0));
        }
        else if (despuesDeFechaUtc.HasValue)
        {
            var fechaUtc = despuesDeFechaUtc.Value.ToUniversalTime();
            consulta = consulta.Where(m => m.FechaEnvio > fechaUtc);
        }

        return await consulta
            .OrderBy(m => m.FechaEnvio)
            .ThenBy(m => m.Id)
            .Take(limite)
            .ToArrayAsync(ct);
    }

    public Task<bool> ExisteMensajeEnConsultaAsync(
        Guid consultaId,
        Guid mensajeId,
        CancellationToken ct = default)
        => _dbContext.MensajesConsulta
            .AsNoTracking()
            .AnyAsync(m => m.ConsultaId == consultaId && m.Id == mensajeId, ct);

    public async Task AgregarAsync(Consulta consulta, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        await _dbContext.Consultas.AddAsync(consulta, ct);
    }

    public async Task AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        await _dbContext.MensajesConsulta.AddAsync(mensaje, ct);
    }
}
