using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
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
                beca.PostulanteEstudianteId))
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
                .ToArray());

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
