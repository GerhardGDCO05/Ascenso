using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadRenovacionInterna;

public sealed class ObtenerDisponibilidadRenovacionInternaQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerDisponibilidadRenovacionInternaQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<DisponibilidadRenovacionInternaDto> HandleAsync(
        ObtenerDisponibilidadRenovacionInternaQuery query,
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

        if (query.MontoSolicitado <= 0.00m
            || decimal.Round(query.MontoSolicitado, 2, MidpointRounding.AwayFromZero) != query.MontoSolicitado)
        {
            throw new ArgumentException(
                "El monto solicitado debe ser mayor que cero y tener como máximo dos decimales.",
                nameof(query));
        }

        if (query.SaldoAnterior is decimal saldo && (saldo < 0m || decimal.Round(saldo, 2) != saldo))
        {
            throw new ArgumentException("El saldo anterior debe ser no negativo y tener como máximo dos decimales.", nameof(query));
        }

        var programa = await _programaInternoReader.ObtenerProgramaPorIdAsync(
            query.ProgramaBecaId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        if (programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(programa.Id, programa.Estado);
        }

        return new DisponibilidadRenovacionInternaDto(
            programa.Id,
            query.PeriodoSolicitadoId,
            query.MontoSolicitado,
            programa.PresupuestoDisponible >= query.MontoSolicitado - (query.SaldoAnterior ?? 0m));
    }
}
