using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;

/// <summary>
/// Modelo de lectura del otorgamiento. Las consultas internas solo proyectan
/// identificadores, estado y cobertura para no exponer datos personales ni
/// bancarios.
/// </summary>
public sealed class ConsultasBeca : IConsultasBeca
{
    private readonly BecasDbContext _contexto;

    public ConsultasBeca(BecasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<DestinoReporteAcademicoDto?> ObtenerDestinoReporteAsync(
        string codigoBeca, CancellationToken cancellationToken = default)
        => _contexto.Becas.AsNoTracking()
            .Where(b => b.CodigoBeca == codigoBeca && b.UniversidadAliadaId.HasValue
                && (b.Estado == EstadoBeca.Activa || b.Estado == EstadoBeca.Suspendida))
            .Select(b => new DestinoReporteAcademicoDto(b.Id, b.ProgramaBecaId,
                b.PeriodoVigenteActualId, b.UniversidadAliadaId!.Value))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<OfertaBecaDto?> ObtenerOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default)
    {
        var oferta = await _contexto.OfertasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(
                registro => registro.Id == ofertaId,
                cancellationToken);

        if (oferta is null)
        {
            return null;
        }

        var beca = await _contexto.Becas
            .AsNoTracking()
            .Where(registro => registro.Id == oferta.BecaId)
            .Select(registro => new
            {
                registro.PeriodoVigenteActualId,
                registro.ProgramaBecaId,
                registro.NombreProgramaSnapshot
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (beca is null)
        {
            return null;
        }

        return MapearOferta(
            oferta,
            beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId,
            beca.NombreProgramaSnapshot);
    }

    public async Task<RecursoOfertaDto?> ObtenerRecursoOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default)
        => await (
                from oferta in _contexto.OfertasBeca.AsNoTracking()
                join beca in _contexto.Becas.AsNoTracking()
                    on oferta.BecaId equals beca.Id
                where oferta.Id == ofertaId
                select new RecursoOfertaDto(
                    oferta.Id,
                    beca.Id,
                    beca.ProgramaBecaId,
                    beca.PostulanteEstudianteId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<RecursoBecaDto?> ObtenerRecursoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
        => await _contexto.Becas
            .AsNoTracking()
            .Where(beca => beca.Id == becaId)
            .Select(beca => new RecursoBecaDto(
                beca.Id,
                beca.ProgramaBecaId,
                beca.PostulanteEstudianteId,
                beca.UniversidadAliadaId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<RecursoCompromisoDto?> ObtenerRecursoCompromisoAsync(
        Guid compromisoId,
        CancellationToken cancellationToken = default)
        => await (
                from compromiso in _contexto.CompromisosBecarios.AsNoTracking()
                join beca in _contexto.Becas.AsNoTracking()
                    on compromiso.BecaId equals beca.Id
                where compromiso.Id == compromisoId
                select new RecursoCompromisoDto(
                    compromiso.Id,
                    beca.Id,
                    beca.ProgramaBecaId,
                    beca.PostulanteEstudianteId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<BecaDto?> ObtenerBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
    {
        var beca = await _contexto.Becas
            .AsNoTracking()
            .Include(registro => registro.Oferta)
            .Include(registro => registro.Compromiso)
            .Include(registro => registro.Suspensiones
                .Where(suspension => suspension.Estado == EstadoSuspension.Vigente))
            .Include(registro => registro.Historial)
            .AsSplitQuery()
            .SingleOrDefaultAsync(registro => registro.Id == becaId, cancellationToken);

        if (beca is null)
        {
            return null;
        }

        return MapearBeca(beca, beca.NombreProgramaSnapshot);
    }

    public async Task<IReadOnlyList<BecaActivaDto>> ConsultarActivasAsync(
        Guid postulanteEstudianteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var filas = await _contexto.Becas
            .AsNoTracking()
            .Where(beca => beca.PostulanteEstudianteId == postulanteEstudianteId
                && beca.PeriodoVigenteActualId == periodoAcademicoId
                && beca.Estado == EstadoBeca.Activa)
            .OrderBy(beca => beca.FechaActivacion)
            .Select(beca => new
            {
                beca.Id,
                beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId,
                Modalidad = beca.CoberturaAplicada.Modalidad,
                beca.CoberturaAplicada.PorcentajeCobertura,
                beca.CoberturaAplicada.MontoFijoPeriodo,
                beca.CoberturaAplicada.Moneda,
                beca.PermiteAcumulacion
            })
            .ToListAsync(cancellationToken);

        return filas
            .Select(fila => new BecaActivaDto(
                fila.Id,
                fila.ProgramaBecaId,
                fila.PeriodoVigenteActualId,
                EstadoBeca.Activa.ACodigo(),
                fila.Modalidad.ACodigo(),
                fila.PorcentajeCobertura,
                fila.MontoFijoPeriodo,
                fila.Moneda,
                fila.PermiteAcumulacion))
            .ToArray();
    }

    public async Task<PaginadoDto<OfertaResumenDto>> ListarOfertasAsync(
        FiltroListadoOfertas filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<OfertaResumenDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from oferta in _contexto.OfertasBeca.AsNoTracking()
            join beca in _contexto.Becas.AsNoTracking()
                on oferta.BecaId equals beca.Id
            select new { Oferta = oferta, Beca = beca };

        if (filtro.PostulanteEstudianteId.HasValue)
        {
            var postulanteId = filtro.PostulanteEstudianteId.Value;
            consulta = consulta.Where(fila => fila.Beca.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.PeriodoAcademicoId.HasValue)
        {
            var periodoId = filtro.PeriodoAcademicoId.Value;
            consulta = consulta.Where(fila => fila.Beca.PeriodoVigenteActualId == periodoId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Oferta.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Oferta.FechaEmision)
            .ThenByDescending(fila => fila.Oferta.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Oferta.Id,
                fila.Oferta.BecaId,
                fila.Beca.CodigoBeca,
                fila.Oferta.PostulacionId,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot,
                fila.Beca.PeriodoVigenteActualId,
                fila.Oferta.Estado,
                fila.Oferta.MontoOfertaPorPeriodo,
                fila.Oferta.MontoTotalEstimadoDuracion,
                fila.Oferta.DuracionPeriodos,
                fila.Oferta.CondicionesSnapshot,
                fila.Oferta.UrlCartaPdfFirebase,
                fila.Oferta.FechaEmision,
                fila.Oferta.FechaVencimientoAceptacion,
                fila.Oferta.FechaRespuesta,
                fila.Oferta.MotivoRechazoOAnulacion
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new OfertaResumenDto(
                fila.Id,
                fila.BecaId,
                fila.CodigoBeca,
                fila.PostulacionId,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.PeriodoVigenteActualId,
                fila.Estado.ACodigo(),
                fila.MontoOfertaPorPeriodo,
                fila.MontoTotalEstimadoDuracion,
                fila.DuracionPeriodos,
                CondicionesPermanenciaDto.Desde(fila.CondicionesSnapshot),
                fila.UrlCartaPdfFirebase,
                fila.FechaEmision,
                fila.FechaVencimientoAceptacion,
                fila.FechaRespuesta,
                fila.MotivoRechazoOAnulacion))
            .ToArray();

        return new PaginadoDto<OfertaResumenDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    public async Task<PaginadoDto<BecaResumenDto>> ListarBecasAsync(
        FiltroListadoBecas filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<BecaResumenDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from beca in _contexto.Becas.AsNoTracking()
            join compromiso in _contexto.CompromisosBecarios.AsNoTracking()
                on beca.Id equals compromiso.BecaId into compromisosGrupo
            from compromiso in compromisosGrupo.DefaultIfEmpty()
            select new { Beca = beca, Compromiso = compromiso };

        if (filtro.PostulanteEstudianteId.HasValue)
        {
            var postulanteId = filtro.PostulanteEstudianteId.Value;
            consulta = consulta.Where(fila => fila.Beca.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.PeriodoAcademicoId.HasValue)
        {
            var periodoId = filtro.PeriodoAcademicoId.Value;
            consulta = consulta.Where(fila => fila.Beca.PeriodoVigenteActualId == periodoId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Beca.Estado == estado);
        }

        if (filtro.EstadoCompromiso.HasValue)
        {
            var estadoCompromiso = filtro.EstadoCompromiso.Value;
            consulta = consulta.Where(fila =>
                fila.Compromiso != null && fila.Compromiso.Estado == estadoCompromiso);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Beca.FechaOtorgamiento)
            .ThenByDescending(fila => fila.Beca.FechaCreacion)
            .ThenByDescending(fila => fila.Beca.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Beca.Id,
                fila.Beca.CodigoBeca,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.PostulacionOrigenId,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot,
                fila.Beca.PeriodoVigenteActualId,
                fila.Beca.PeriodosCursados,
                fila.Beca.DuracionTotalPeriodos,
                fila.Beca.Estado,
                ModalidadCobertura = fila.Beca.CoberturaAplicada.Modalidad,
                fila.Beca.CoberturaAplicada.PorcentajeCobertura,
                fila.Beca.MontoComprometidoPeriodoActual,
                fila.Beca.MontoDesembolsadoPeriodoActual,
                fila.Beca.RequiereCompromisoFirmado,
                fila.Beca.CompromisoFirmadoAprobado,
                CompromisoId = fila.Compromiso != null ? (Guid?)fila.Compromiso.Id : null,
                EstadoCompromiso = fila.Compromiso != null ? (EstadoCompromiso?)fila.Compromiso.Estado : null,
                fila.Beca.HabilitadaParaDesembolso,
                fila.Beca.FechaOtorgamiento,
                fila.Beca.FechaActivacion,
                fila.Beca.FechaConclusionORevocacion
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new BecaResumenDto(
                fila.Id,
                fila.CodigoBeca,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.PostulacionOrigenId,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.PeriodoVigenteActualId,
                fila.PeriodosCursados,
                fila.DuracionTotalPeriodos,
                fila.Estado.ACodigo(),
                fila.ModalidadCobertura.ACodigo(),
                fila.PorcentajeCobertura,
                fila.MontoComprometidoPeriodoActual,
                fila.MontoDesembolsadoPeriodoActual,
                fila.RequiereCompromisoFirmado,
                fila.CompromisoFirmadoAprobado,
                fila.CompromisoId,
                fila.EstadoCompromiso?.ACodigo(),
                fila.HabilitadaParaDesembolso,
                fila.FechaOtorgamiento,
                fila.FechaActivacion,
                fila.FechaConclusionORevocacion))
            .ToArray();

        return new PaginadoDto<BecaResumenDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    public async Task<PaginadoDto<DesembolsoListadoDto>> ListarDesembolsosAsync(
        FiltroListadoDesembolsos filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<DesembolsoListadoDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from desembolso in _contexto.Desembolsos.AsNoTracking()
            join calendario in _contexto.CalendariosDesembolso.AsNoTracking()
                on desembolso.CalendarioDesembolsoId equals calendario.Id
            join beca in _contexto.Becas.AsNoTracking()
                on desembolso.BecaId equals beca.Id
            join datosPago in _contexto.DatosPagoBecarios.AsNoTracking()
                on desembolso.DatosPagoBecarioId equals datosPago.Id into datosPagoGrupo
            from datosPago in datosPagoGrupo.DefaultIfEmpty()
            select new
            {
                Desembolso = desembolso,
                Calendario = calendario,
                Beca = beca,
                NombreBanco = datosPago != null ? datosPago.NombreBanco : null
            };

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.PeriodoAcademicoId.HasValue)
        {
            var periodoId = filtro.PeriodoAcademicoId.Value;
            consulta = consulta.Where(fila => fila.Calendario.PeriodoAcademicoId == periodoId);
        }

        if (filtro.BecaId.HasValue)
        {
            var becaId = filtro.BecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.Id == becaId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Desembolso.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron))
                || (fila.Desembolso.ReferenciaBancaria != null
                    && EF.Functions.ILike(fila.Desembolso.ReferenciaBancaria, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Desembolso.FechaProgramada)
            .ThenBy(fila => fila.Desembolso.NumeroCuota)
            .ThenByDescending(fila => fila.Desembolso.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Desembolso.Id,
                fila.Desembolso.CalendarioDesembolsoId,
                IdBeca = fila.Beca.Id,
                fila.Beca.CodigoBeca,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot,
                fila.Calendario.PeriodoAcademicoId,
                fila.Desembolso.NumeroCuota,
                fila.Calendario.NumeroCuotas,
                fila.Desembolso.MontoProgramado,
                fila.Desembolso.MontoEjecutado,
                fila.Desembolso.FechaProgramada,
                fila.Desembolso.FechaEjecucionEfectiva,
                fila.Desembolso.Destinatario,
                fila.Desembolso.MetodoPago,
                fila.Desembolso.ReferenciaBancaria,
                fila.NombreBanco,
                fila.Desembolso.Estado,
                fila.Desembolso.EsVigente,
                fila.Desembolso.DesembolsoOrigenReintentoId,
                fila.Desembolso.ObservacionIncidenciaBancaria,
                IncidenciaAbiertaId = _contexto.IncidenciasDesembolso
                    .AsNoTracking()
                    .Where(inc => inc.DesembolsoId == fila.Desembolso.Id
                        && inc.Estado == EstadoIncidencia.Abierta)
                    .OrderByDescending(inc => inc.FechaCreacion)
                    .Select(inc => (Guid?)inc.Id)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new DesembolsoListadoDto(
                fila.Id,
                fila.CalendarioDesembolsoId,
                fila.IdBeca,
                fila.CodigoBeca,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.PeriodoAcademicoId,
                fila.NumeroCuota,
                fila.NumeroCuotas,
                fila.MontoProgramado,
                fila.MontoEjecutado,
                fila.FechaProgramada,
                fila.FechaEjecucionEfectiva,
                fila.Destinatario.ACodigo(),
                fila.MetodoPago?.ACodigo(),
                fila.ReferenciaBancaria,
                fila.NombreBanco,
                fila.Estado.ACodigo(),
                fila.EsVigente,
                fila.DesembolsoOrigenReintentoId,
                fila.ObservacionIncidenciaBancaria,
                fila.IncidenciaAbiertaId))
            .ToArray();

        return new PaginadoDto<DesembolsoListadoDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    public async Task<IReadOnlyList<DatosPagoResumenDto>> ListarDatosPagoAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
    {
        var filas = await _contexto.DatosPagoBecarios
            .AsNoTracking()
            .Where(datos => datos.BecaId == becaId)
            .OrderByDescending(datos => datos.Estado == EstadoDatosPago.Activo)
            .ThenByDescending(datos => datos.FechaCreacion)
            .Select(datos => new
            {
                datos.Id,
                datos.BecaId,
                datos.NombreBanco,
                datos.CodigoBanco,
                datos.TipoCuenta,
                datos.DocumentoTitular,
                datos.Estado,
                datos.FechaCreacion
            })
            .ToListAsync(cancellationToken);

        return filas
            .Select(fila => new DatosPagoResumenDto(
                fila.Id,
                fila.BecaId,
                fila.NombreBanco,
                fila.CodigoBanco,
                fila.TipoCuenta.ACodigo(),
                fila.DocumentoTitular,
                fila.Estado.ACodigo(),
                fila.FechaCreacion))
            .ToArray();
    }

    public async Task<PaginadoDto<RenovacionResumenDto>> ListarRenovacionesAsync(
        FiltroListadoRenovaciones filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<RenovacionResumenDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from solicitud in _contexto.SolicitudesRenovacion.AsNoTracking()
            join beca in _contexto.Becas.AsNoTracking()
                on solicitud.BecaId equals beca.Id
            select new { Solicitud = solicitud, Beca = beca };

        if (filtro.PostulanteEstudianteId.HasValue)
        {
            var postulanteId = filtro.PostulanteEstudianteId.Value;
            consulta = consulta.Where(fila => fila.Beca.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.PeriodoAcademicoId.HasValue)
        {
            var periodoId = filtro.PeriodoAcademicoId.Value;
            consulta = consulta.Where(fila =>
                fila.Solicitud.PeriodoSolicitadoId == periodoId
                || fila.Solicitud.PeriodoOrigenId == periodoId);
        }

        if (filtro.BecaId.HasValue)
        {
            var becaId = filtro.BecaId.Value;
            consulta = consulta.Where(fila => fila.Solicitud.BecaId == becaId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Solicitud.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Solicitud.FechaSolicitud)
            .ThenByDescending(fila => fila.Solicitud.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Solicitud.Id,
                fila.Solicitud.BecaId,
                fila.Beca.CodigoBeca,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot,
                fila.Solicitud.PeriodoOrigenId,
                fila.Solicitud.PeriodoSolicitadoId,
                fila.Solicitud.FechaSolicitud,
                fila.Solicitud.FechaLimiteVentanaRenovacion,
                fila.Solicitud.CumpleRendimientoAcademico,
                fila.Solicitud.TienePresupuestoDisponible,
                fila.Solicitud.Estado,
                fila.Solicitud.MontoSolicitado,
                fila.Solicitud.MontoReservadoRenovacion,
                fila.Solicitud.ReservaPresupuestoId,
                fila.Solicitud.MotivoDecision,
                fila.Solicitud.FechaDecision
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new RenovacionResumenDto(
                fila.Id,
                fila.BecaId,
                fila.CodigoBeca,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.PeriodoOrigenId,
                fila.PeriodoSolicitadoId,
                fila.FechaSolicitud,
                fila.FechaLimiteVentanaRenovacion,
                fila.CumpleRendimientoAcademico,
                fila.TienePresupuestoDisponible,
                fila.Estado.ACodigo(),
                fila.MontoSolicitado,
                fila.MontoReservadoRenovacion,
                fila.ReservaPresupuestoId,
                fila.MotivoDecision,
                fila.FechaDecision))
            .ToArray();

        return new PaginadoDto<RenovacionResumenDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    public async Task<PaginadoDto<PausaResumenDto>> ListarPausasAsync(
        FiltroListadoPausas filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<PausaResumenDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from pausa in _contexto.PausasAplazamientos.AsNoTracking()
            join beca in _contexto.Becas.AsNoTracking()
                on pausa.BecaId equals beca.Id
            select new { Pausa = pausa, Beca = beca };

        if (filtro.PostulanteEstudianteId.HasValue)
        {
            var postulanteId = filtro.PostulanteEstudianteId.Value;
            consulta = consulta.Where(fila => fila.Beca.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.BecaId.HasValue)
        {
            var becaId = filtro.BecaId.Value;
            consulta = consulta.Where(fila => fila.Pausa.BecaId == becaId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Pausa.Estado == estado);
        }

        if (filtro.TipoPausa.HasValue)
        {
            var tipo = filtro.TipoPausa.Value;
            consulta = consulta.Where(fila => fila.Pausa.TipoPausa == tipo);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Pausa.NumeroSolicitud, patron)
                || EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Pausa.FechaSolicitud)
            .ThenByDescending(fila => fila.Pausa.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Pausa.Id,
                fila.Pausa.NumeroSolicitud,
                fila.Pausa.BecaId,
                fila.Beca.CodigoBeca,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot,
                fila.Pausa.TipoPausa,
                fila.Pausa.Motivo,
                fila.Pausa.JustificacionDictamen,
                fila.Pausa.FechaInicio,
                fila.Pausa.FechaFinEstimada,
                fila.Pausa.FechaFinReal,
                fila.Pausa.FechaRevisionObligatoria,
                fila.Pausa.DuracionPeriodosSolicitada,
                fila.Pausa.Estado,
                fila.Pausa.UrlDocumentoSoporteFirebase,
                fila.Pausa.TamanioDocumentoSoporteBytes,
                fila.Pausa.RequisitosReactivacion,
                fila.Pausa.SuspensionDesembolsoId,
                fila.Pausa.ReporteAcademicoReactivacionId,
                fila.Pausa.FechaSolicitud,
                fila.Pausa.FechaAprobacion
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new PausaResumenDto(
                fila.Id,
                fila.NumeroSolicitud,
                fila.BecaId,
                fila.CodigoBeca,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.TipoPausa.ACodigo(),
                fila.Motivo,
                fila.JustificacionDictamen,
                fila.FechaInicio,
                fila.FechaFinEstimada,
                fila.FechaFinReal,
                fila.FechaRevisionObligatoria,
                fila.DuracionPeriodosSolicitada,
                fila.Estado.ACodigo(),
                fila.UrlDocumentoSoporteFirebase,
                fila.TamanioDocumentoSoporteBytes,
                fila.RequisitosReactivacion,
                fila.SuspensionDesembolsoId,
                fila.ReporteAcademicoReactivacionId,
                fila.FechaSolicitud,
                fila.FechaAprobacion))
            .ToArray();

        return new PaginadoDto<PausaResumenDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    public async Task<PaginadoDto<ReporteAcademicoResumenDto>> ListarReportesAcademicosAsync(
        FiltroListadoReportesAcademicos filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ProgramasPermitidos is { Count: 0 })
        {
            return new PaginadoDto<ReporteAcademicoResumenDto>([], filtro.Pagina, filtro.TamanoPagina, 0);
        }

        var consulta =
            from reporte in _contexto.ReportesAcademicos.AsNoTracking()
                .Include(r => r.Evaluacion!).ThenInclude(e => e.DetalleCondiciones)
            join beca in _contexto.Becas.AsNoTracking()
                on reporte.BecaId equals beca.Id
            select new { Reporte = reporte, Beca = beca };

        if (filtro.PostulanteEstudianteId.HasValue)
        {
            var postulanteId = filtro.PostulanteEstudianteId.Value;
            consulta = consulta.Where(fila => fila.Beca.PostulanteEstudianteId == postulanteId);
        }

        if (filtro.ProgramasPermitidos is not null)
        {
            var programasPermitidos = filtro.ProgramasPermitidos.ToArray();
            consulta = consulta.Where(fila => programasPermitidos.Contains(fila.Beca.ProgramaBecaId));
        }

        if (filtro.ProgramaBecaId.HasValue)
        {
            var programaId = filtro.ProgramaBecaId.Value;
            consulta = consulta.Where(fila => fila.Beca.ProgramaBecaId == programaId);
        }

        if (filtro.PeriodoAcademicoId.HasValue)
        {
            var periodoId = filtro.PeriodoAcademicoId.Value;
            consulta = consulta.Where(fila => fila.Reporte.PeriodoAcademicoId == periodoId);
        }

        if (filtro.BecaId.HasValue)
        {
            var becaId = filtro.BecaId.Value;
            consulta = consulta.Where(fila => fila.Reporte.BecaId == becaId);
        }

        if (filtro.Estado.HasValue)
        {
            var estado = filtro.Estado.Value;
            consulta = consulta.Where(fila => fila.Reporte.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var patron = $"%{EscaparPatronLike(filtro.Busqueda.Trim())}%";
            consulta = consulta.Where(fila =>
                EF.Functions.ILike(fila.Beca.CodigoBeca, patron)
                || EF.Functions.ILike(fila.Beca.NumeroDocumentoEstudiante, patron)
                || (fila.Beca.NombreProgramaSnapshot != null
                    && EF.Functions.ILike(fila.Beca.NombreProgramaSnapshot, patron)));
        }

        var totalRegistros = await consulta.CountAsync(cancellationToken);

        var filas = await consulta
            .OrderByDescending(fila => fila.Reporte.FechaEntrega)
            .ThenByDescending(fila => fila.Reporte.Id)
            .Skip((filtro.Pagina - 1) * filtro.TamanoPagina)
            .Take(filtro.TamanoPagina)
            .Select(fila => new
            {
                fila.Reporte,
                fila.Beca.CodigoBeca,
                fila.Beca.PostulanteEstudianteId,
                fila.Beca.NumeroDocumentoEstudiante,
                fila.Beca.ProgramaBecaId,
                fila.Beca.NombreProgramaSnapshot
            })
            .ToListAsync(cancellationToken);

        var items = filas
            .Select(fila => new ReporteAcademicoResumenDto(
                fila.Reporte.Id,
                fila.Reporte.BecaId,
                fila.CodigoBeca,
                fila.PostulanteEstudianteId,
                fila.NumeroDocumentoEstudiante,
                fila.ProgramaBecaId,
                fila.NombreProgramaSnapshot,
                fila.Reporte.PeriodoAcademicoId,
                fila.Reporte.PromedioPeriodo,
                fila.Reporte.MateriasAprobadas,
                fila.Reporte.MateriasReprobadas,
                fila.Reporte.MateriasCursando,
                fila.Reporte.CreditosAprobados,
                fila.Reporte.HorasServicioCumplidas,
                fila.Reporte.EstadoMatricula.ACodigo(),
                fila.Reporte.UrlComprobanteNotasFirebase,
                fila.Reporte.HashComprobanteSha256,
                fila.Reporte.TamanioComprobanteBytes,
                fila.Reporte.TipoMimeComprobante,
                fila.Reporte.FuenteEntrega.ACodigo(),
                fila.Reporte.UniversidadAliadaId,
                fila.Reporte.FechaEntrega,
                fila.Reporte.FechaLimitePeriodo,
                fila.Reporte.EntregaTardia,
                fila.Reporte.Estado.ACodigo(),
                fila.Reporte.RevisadoPorUsuarioId,
                fila.Reporte.FechaRevision,
                fila.Reporte.Evaluacion is null
                    ? null
                    : EvaluacionPermanenciaDto.Desde(fila.Reporte.Evaluacion)))
            .ToArray();

        return new PaginadoDto<ReporteAcademicoResumenDto>(
            items,
            filtro.Pagina,
            filtro.TamanoPagina,
            totalRegistros);
    }

    private static string EscaparPatronLike(string texto)
        => texto
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    private static BecaDto MapearBeca(Beca beca, string? nombrePrograma)
        => new(
            beca.Id,
            beca.CodigoBeca,
            beca.PostulanteEstudianteId,
            beca.PostulacionOrigenId,
            beca.ProgramaBecaId,
            nombrePrograma,
            beca.ConvocatoriaOrigenId,
            beca.PeriodoVigenteActualId,
            beca.PeriodosCursados,
            beca.DuracionTotalPeriodos,
            beca.Estado.ACodigo(),
            beca.TipoCierre?.ACodigo(),
            PoliticaCoberturaDto.Desde(beca.CoberturaAplicada),
            beca.MontoComprometidoPeriodoActual,
            beca.MontoDesembolsadoPeriodoActual,
            beca.PermiteAcumulacion,
            beca.RequiereCompromisoFirmado,
            beca.CompromisoFirmadoAprobado,
            beca.HabilitadaParaDesembolso,
            beca.FechaOtorgamiento,
            beca.FechaActivacion,
            beca.FechaConclusionORevocacion,
            beca.Oferta is null
                ? null
                : MapearOferta(
                    beca.Oferta,
                    beca.ProgramaBecaId,
                    beca.PeriodoVigenteActualId,
                    nombrePrograma),
            beca.Compromiso is null ? null : MapearCompromiso(beca.Compromiso),
            beca.Historial
                .OrderBy(historial => historial.FechaCambio)
                .Select(MapearHistorial)
                .ToArray(),
            beca.Estado == EstadoBeca.Suspendida && beca.Suspensiones.SingleOrDefault() is { } suspension
                ? new SuspensionVigenteDto(
                    suspension.Id,
                    suspension.MotivoSuspension,
                    suspension.RequisitosParaReanudar,
                    suspension.FechaInicio,
                    suspension.FechaRevisionProgramada,
                    suspension.EsIndefinida,
                    suspension.TipoSuspension.ACodigo())
                : null);

    private static OfertaBecaDto MapearOferta(
        OfertaBeca oferta,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string? nombrePrograma)
        => new(
            oferta.Id,
            oferta.BecaId,
            oferta.PostulacionId,
            programaBecaId,
            nombrePrograma,
            periodoAcademicoId,
            oferta.Estado.ACodigo(),
            oferta.MontoOfertaPorPeriodo,
            oferta.MontoTotalEstimadoDuracion,
            oferta.DuracionPeriodos,
            CondicionesPermanenciaDto.Desde(oferta.CondicionesSnapshot),
            oferta.UrlCartaPdfFirebase,
            oferta.FechaEmision,
            oferta.FechaVencimientoAceptacion,
            oferta.FechaRespuesta,
            oferta.MotivoRechazoOAnulacion);

    private static CompromisoBecarioDto MapearCompromiso(CompromisoBecario compromiso)
        => new(
            compromiso.Id,
            compromiso.BecaId,
            compromiso.Estado.ACodigo(),
            compromiso.NumeroIntentoCarga,
            compromiso.UrlPlantillaGeneradaFirebase,
            compromiso.UrlPdfFirmadoFirebase,
            compromiso.FechaCargaFirma,
            compromiso.ObservacionesRevision,
            compromiso.RevisadoPorCoordinadorId,
            compromiso.FechaRevision);

    private static HistorialEstadoBecaDto MapearHistorial(HistorialEstadoBeca historial)
        => HistorialEstadoBecaDto.Desde(
            historial.Id,
            historial.TipoEntidad,
            historial.EstadoBecaAnterior,
            historial.EstadoBecaNuevo,
            historial.EstadoOfertaAnterior,
            historial.EstadoOfertaNuevo,
            historial.EstadoCompromisoAnterior,
            historial.EstadoCompromisoNuevo,
            historial.FechaCambio,
            historial.UsuarioAutorId,
            historial.Motivo,
            historial.JustificacionDetallada,
            historial.EstadoTerminalIrreversible);
}
