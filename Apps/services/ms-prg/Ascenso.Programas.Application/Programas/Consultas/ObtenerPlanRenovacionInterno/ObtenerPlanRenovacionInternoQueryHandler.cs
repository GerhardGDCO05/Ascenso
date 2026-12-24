using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.ObjetosValor;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanRenovacionInterno;

public sealed class ObtenerPlanRenovacionInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerPlanRenovacionInternoQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<PlanRenovacionInternoDto> HandleAsync(
        ObtenerPlanRenovacionInternoQuery query,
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

        var datos = await _programaInternoReader.ObtenerDatosPlanRenovacionAsync(
            query.ProgramaBecaId,
            query.PeriodoSolicitadoId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        var programa = datos.Programa;

        if (programa.Estado is not (EstadoProgramaBeca.Configurado or EstadoProgramaBeca.Activo))
        {
            throw new ProgramaBecaInactivoException(programa.Id, programa.Estado);
        }

        var plan = datos.Plan;
        var costo = datos.CostoMatriculaVigente;

        if (programa.CondicionesPermanencia is null
            || plan is null
            || !plan.Activo
            || plan.Cuotas.Count == 0
            || costo is null
            || costo.Estado != EstadoVersionCosto.Vigente
            || !string.Equals(costo.Moneda, "USD", StringComparison.OrdinalIgnoreCase)
            || costo.MontoReferenciaMatricula <= 0.00m
            || decimal.Round(costo.MontoReferenciaMatricula, 2, MidpointRounding.AwayFromZero) != costo.MontoReferenciaMatricula
            || (plan.RequiereNuevaFirma && !programa.RequiereCompromisoFirmado)
            || (programa.RequiereCompromisoFirmado && string.IsNullOrWhiteSpace(plan.UrlPlantillaCompromiso)))
        {
            throw new PlanRenovacionNoEncontradoException(query.ProgramaBecaId, query.PeriodoSolicitadoId);
        }

        var montoEsperado = CalcularMontoPorPeriodo(programa.PoliticaCobertura, costo.MontoReferenciaMatricula);
        var cuotasOrdenadas = plan.Cuotas
            .OrderBy(cuota => cuota.NumeroCuota)
            .Select(cuota => new CuotaPlanDesembolsoInternoDto(
                cuota.NumeroCuota,
                cuota.FechaProgramada,
                cuota.Monto))
            .ToArray();

        if (montoEsperado <= 0.00m || cuotasOrdenadas.Sum(cuota => cuota.Monto) != montoEsperado)
        {
            throw new PlanRenovacionNoEncontradoException(query.ProgramaBecaId, query.PeriodoSolicitadoId);
        }

        return new PlanRenovacionInternoDto(
            programa.Id,
            query.PeriodoSolicitadoId,
            programa.Nombre,
            programa.PermiteAcumulacion,
            new CostoMatriculaRenovacionInternoDto(
                costo.Id,
                query.PeriodoSolicitadoId,
                costo.MontoReferenciaMatricula,
                costo.Moneda,
                costo.NumeroVersion,
                DateOnly.FromDateTime(costo.FechaVigenciaDesde.UtcDateTime),
                costo.FechaVigenciaHasta.HasValue
                    ? DateOnly.FromDateTime(costo.FechaVigenciaHasta.Value.UtcDateTime)
                    : null,
                costo.Estado.ACodigo()),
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
            programa.RequiereCompromisoFirmado,
            plan.RequiereNuevaFirma,
            plan.UrlPlantillaCompromiso,
            plan.Frecuencia.ACodigo(),
            plan.Destinatario.ACodigo(),
            plan.FechaInicio,
            plan.FechaFin,
            cuotasOrdenadas);
    }

    private static decimal CalcularMontoPorPeriodo(
        PoliticaCobertura politicaCobertura,
        decimal costoMatriculaReferencia)
    {
        var monto = politicaCobertura.Modalidad switch
        {
            ModalidadCobertura.Total => costoMatriculaReferencia,
            ModalidadCobertura.Parcial => costoMatriculaReferencia * politicaCobertura.PorcentajeCobertura / 100m,
            ModalidadCobertura.MontoFijo => politicaCobertura.MontoFijoPeriodo,
            _ => 0.00m
        };

        return decimal.Round(monto, 2, MidpointRounding.AwayFromZero);
    }
}
