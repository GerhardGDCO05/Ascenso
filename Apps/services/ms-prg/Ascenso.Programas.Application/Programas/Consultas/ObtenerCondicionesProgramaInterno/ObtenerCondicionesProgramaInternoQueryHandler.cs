using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCondicionesProgramaInterno;

public sealed class ObtenerCondicionesProgramaInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;
    private readonly IRelojConvocatorias _reloj;

    public ObtenerCondicionesProgramaInternoQueryHandler(
        IProgramaInternoReader programaInternoReader,
        IRelojConvocatorias reloj)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<CondicionesProgramaInternoDto> HandleAsync(
        ObtenerCondicionesProgramaInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        if (query.CarreraId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la carrera es obligatorio.", nameof(query));
        }

        if (query.PeriodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período académico es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosCondicionesAsync(
            query.ProgramaBecaId,
            query.CarreraId,
            query.PeriodoAcademicoId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        var programa = datos.Programa;

        if (datos.Carrera is null
            || !datos.Carrera.Activa
            || datos.Universidad is null
            || programa.CriteriosElegibilidad is null
            || !programa.CriteriosElegibilidad.CarrerasElegiblesIds.Contains(query.CarreraId))
        {
            throw new CarreraElegibleNoEncontradaException(query.CarreraId);
        }

        var fechaReferencia = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);
        var convenioVigente = datos.Universidad.Estado == EstadoUniversidad.Activa
            ? datos.Universidad.Convenios
                .Where(convenio => convenio.Estado == EstadoConvenio.Vigente && convenio.FechaFin >= fechaReferencia)
                .OrderByDescending(convenio => convenio.FechaFin)
                .FirstOrDefault()
            : null;

        if (convenioVigente is null)
        {
            throw new ConvenioUniversidadVencidoException(datos.Universidad.Id);
        }

        if (programa.CondicionesPermanencia is null || datos.CostoMatriculaVigente is null)
        {
            throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);
        }

        var costo = datos.CostoMatriculaVigente;

        return new CondicionesProgramaInternoDto(
            programa.Id,
            programa.Codigo,
            programa.Nombre,
            programa.DuracionPeriodos,
            programa.PermiteAcumulacion,
            programa.RequiereCompromisoFirmado,
            programa.Estado.ACodigo(),
            datos.Carrera.Id,
            query.PeriodoAcademicoId,
            datos.Universidad.Id,
            new PoliticaCoberturaInternaDto(
                programa.PoliticaCobertura.Modalidad.ACodigo(),
                programa.PoliticaCobertura.PorcentajeCobertura,
                programa.PoliticaCobertura.MontoFijoPeriodo,
                programa.PoliticaCobertura.Moneda),
            new CondicionesPermanenciaInternaDto(
                programa.CondicionesPermanencia.PromedioMinimoRenovacion,
                programa.CondicionesPermanencia.MateriasMinimasAprobadas,
                programa.CondicionesPermanencia.MaximoMateriasReprobadas,
                programa.CondicionesPermanencia.HorasServicioPorPeriodo,
                programa.CondicionesPermanencia.ConsecuenciaIncumplimiento.ACodigo()),
            new CostoMatriculaInternoDto(
                costo.Id,
                costo.CarreraElegibleId,
                query.PeriodoAcademicoId,
                costo.MontoReferenciaMatricula,
                costo.Moneda,
                costo.NumeroVersion,
                DateOnly.FromDateTime(costo.FechaVigenciaDesde.UtcDateTime),
                costo.FechaVigenciaHasta.HasValue
                    ? DateOnly.FromDateTime(costo.FechaVigenciaHasta.Value.UtcDateTime)
                    : null,
                costo.Estado.ACodigo()),
            new ConvenioInternoDto(
                datos.Universidad.Id,
                convenioVigente.Id,
                convenioVigente.Estado.ACodigo(),
                convenioVigente.FechaFin));
    }
}
