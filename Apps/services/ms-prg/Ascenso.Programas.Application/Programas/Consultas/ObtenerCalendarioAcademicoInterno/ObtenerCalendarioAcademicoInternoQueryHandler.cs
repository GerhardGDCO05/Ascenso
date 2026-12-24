using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCalendarioAcademicoInterno;

public sealed class ObtenerCalendarioAcademicoInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerCalendarioAcademicoInternoQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<CalendarioAcademicoInternoDto> HandleAsync(
        ObtenerCalendarioAcademicoInternoQuery query,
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

        if (datos.Programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(datos.Programa.Id, datos.Programa.Estado);
        }

        if (datos.Calendario is null || !datos.Calendario.Activo)
        {
            throw new CalendarioAcademicoNoEncontradoException(query.ProgramaBecaId, query.PeriodoAcademicoId);
        }

        return new CalendarioAcademicoInternoDto(
            datos.Calendario.ProgramaBecaId,
            datos.Calendario.PeriodoAcademicoId,
            datos.Calendario.FechaLimiteReporteAcademico,
            datos.Calendario.Activo);
    }
}
