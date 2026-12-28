using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPoliticaPausaInterna;

public sealed class ObtenerPoliticaPausaInternaQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerPoliticaPausaInternaQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<PoliticaPausaInternaDto> HandleAsync(
        ObtenerPoliticaPausaInternaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        if (query.PeriodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período académico es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosCalendarioAcademicoAsync(
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        var programa = datos.Programa;

        if (programa.Estado != EstadoProgramaBeca.Activo)
        {
            throw new ProgramaBecaInactivoException(programa.Id, programa.Estado);
        }

        if (programa.CondicionesPermanencia is null
            || programa.CondicionesPermanencia.DuracionMaximaPausaPeriodos < 0)
        {
            throw new PoliticaPausaNoEncontradaException(query.ProgramaBecaId, query.PeriodoAcademicoId);
        }

        if (datos.Calendario is null || !datos.Calendario.Activo)
        {
            throw new PoliticaPausaNoEncontradaException(query.ProgramaBecaId, query.PeriodoAcademicoId, sinCalendario: true);
        }

        return new PoliticaPausaInternaDto(
            programa.Id,
            datos.Calendario.PeriodoAcademicoId,
            programa.CondicionesPermanencia.DuracionMaximaPausaPeriodos,
            programa.Estado.ACodigo());
    }
}
