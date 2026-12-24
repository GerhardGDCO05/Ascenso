using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPeriodoSiguienteRenovacionInterno;

public sealed class ObtenerPeriodoSiguienteRenovacionInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerPeriodoSiguienteRenovacionInternoQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<PeriodoSiguienteRenovacionInternoDto> HandleAsync(
        ObtenerPeriodoSiguienteRenovacionInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        if (query.PeriodoOrigenId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período de origen es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosPeriodoSiguienteRenovacionAsync(
            query.ProgramaBecaId,
            query.PeriodoOrigenId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        if (datos.Programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(datos.Programa.Id, datos.Programa.Estado);
        }

        if (datos.CalendarioOrigen is null
            || !datos.CalendarioOrigen.PeriodoSiguienteId.HasValue
            || datos.CalendarioOrigen.PeriodoSiguienteId.Value == Guid.Empty
            || datos.CalendarioOrigen.PeriodoSiguienteId.Value == query.PeriodoOrigenId)
        {
            throw new PeriodoSiguienteNoEncontradoException(query.ProgramaBecaId, query.PeriodoOrigenId);
        }

        var periodoSiguienteId = datos.CalendarioOrigen.PeriodoSiguienteId.Value;

        if (datos.Programa.CondicionesPermanencia is null
            || datos.CalendarioSiguiente is null
            || !datos.CalendarioSiguiente.VentanaRenovacionInicio.HasValue
            || !datos.CalendarioSiguiente.VentanaRenovacionFin.HasValue)
        {
            throw new VentanaRenovacionNoEncontradaException(query.ProgramaBecaId, periodoSiguienteId);
        }

        var ventana = new VentanaRenovacionAnidadaDto(
            datos.CalendarioSiguiente.PeriodoAcademicoId,
            datos.CalendarioSiguiente.VentanaRenovacionInicio.Value,
            datos.CalendarioSiguiente.VentanaRenovacionFin.Value,
            datos.CalendarioSiguiente.Activo,
            datos.Programa.CondicionesPermanencia.PermiteRenovacionTardiaExcepcional);

        return new PeriodoSiguienteRenovacionInternoDto(
            datos.Programa.Id,
            query.PeriodoOrigenId,
            periodoSiguienteId,
            ventana);
    }
}
