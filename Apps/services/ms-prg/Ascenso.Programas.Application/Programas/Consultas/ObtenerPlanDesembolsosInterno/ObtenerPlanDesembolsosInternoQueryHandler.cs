using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;

public sealed class ObtenerPlanDesembolsosInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerPlanDesembolsosInternoQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<PlanDesembolsoInternoDto> HandleAsync(
        ObtenerPlanDesembolsosInternoQuery query,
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

        var datos = await _programaInternoReader.ObtenerDatosPlanDesembolsosAsync(
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        if (datos.Programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(datos.Programa.Id, datos.Programa.Estado);
        }

        if (datos.Plan is null || !datos.Plan.Activo || datos.Plan.Cuotas.Count == 0)
        {
            throw new PlanDesembolsosNoEncontradoException(query.ProgramaBecaId, query.PeriodoAcademicoId);
        }

        var cuotas = datos.Plan.Cuotas
            .OrderBy(cuota => cuota.NumeroCuota)
            .Select(cuota => new CuotaPlanDesembolsoInternoDto(
                cuota.NumeroCuota,
                cuota.FechaProgramada,
                cuota.Monto))
            .ToArray();

        return new PlanDesembolsoInternoDto(
            datos.Plan.ProgramaBecaId,
            datos.Plan.PeriodoAcademicoId,
            datos.Plan.Frecuencia.ACodigo(),
            datos.Plan.Destinatario.ACodigo(),
            datos.Plan.FechaInicio,
            datos.Plan.FechaFin,
            cuotas);
    }
}
