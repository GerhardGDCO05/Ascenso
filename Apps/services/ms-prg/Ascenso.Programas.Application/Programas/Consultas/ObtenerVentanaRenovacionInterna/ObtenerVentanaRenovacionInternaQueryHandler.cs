using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerVentanaRenovacionInterna;

public sealed class ObtenerVentanaRenovacionInternaQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerVentanaRenovacionInternaQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<VentanaRenovacionInternaDto> HandleAsync(
        ObtenerVentanaRenovacionInternaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        if (query.PeriodoSolicitadoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período solicitado es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosCalendarioAcademicoAsync(
            query.ProgramaBecaId,
            query.PeriodoSolicitadoId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        if (datos.Programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(datos.Programa.Id, datos.Programa.Estado);
        }

        if (datos.Programa.CondicionesPermanencia is null
            || datos.Calendario is null
            || !datos.Calendario.VentanaRenovacionInicio.HasValue
            || !datos.Calendario.VentanaRenovacionFin.HasValue)
        {
            throw new VentanaRenovacionNoEncontradaException(query.ProgramaBecaId, query.PeriodoSolicitadoId);
        }

        return new VentanaRenovacionInternaDto(
            datos.Calendario.ProgramaBecaId,
            datos.Calendario.PeriodoAcademicoId,
            datos.Calendario.VentanaRenovacionInicio.Value,
            datos.Calendario.VentanaRenovacionFin.Value,
            datos.Calendario.Activo,
            datos.Programa.CondicionesPermanencia.PermiteRenovacionTardiaExcepcional);
    }
}
