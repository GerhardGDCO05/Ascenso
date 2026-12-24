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

        var programa = await _programaInternoReader.ObtenerProgramaPorIdAsync(
            query.ProgramaBecaId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        if (programa.Estado != EstadoProgramaBeca.Activo)
        {
            throw new ProgramaBecaInactivoException(programa.Id, programa.Estado);
        }

        if (programa.CondicionesPermanencia is null
            || programa.CondicionesPermanencia.DuracionMaximaPausaPeriodos < 0)
        {
            throw new PoliticaPausaNoEncontradaException(query.ProgramaBecaId, query.PeriodoAcademicoId);
        }

        return new PoliticaPausaInternaDto(
            programa.Id,
            query.PeriodoAcademicoId,
            programa.CondicionesPermanencia.DuracionMaximaPausaPeriodos,
            programa.Estado.ACodigo());
    }
}
