using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Calendario.Servicios;

/// <summary>
/// Política pura de dominio que gobierna la secuencia estricta de activación manual
/// y el cálculo de alerta preventiva del calendario académico (RF-38 / HU 38.2 / RN-PLT-04).
/// </summary>
public static class PoliticaActivacionCalendario
{
    public static (PeriodoAcademico? VigenteActual, PeriodoAcademico? SiguienteElegible)
        DeterminarSiguienteProgramadoElegible(IReadOnlyCollection<PeriodoAcademico> todosLosPeriodos)
    {
        ArgumentNullException.ThrowIfNull(todosLosPeriodos);

        var ordenados = todosLosPeriodos
            .OrderBy(p => p.OrdenSecuencia)
            .ToArray();

        var vigenteActual = ordenados.FirstOrDefault(p => p.EsActual || p.Estado == EstadoPeriodo.Vigente);

        if (vigenteActual is not null)
        {
            var siguienteInmediato = ordenados
                .FirstOrDefault(p => p.OrdenSecuencia > vigenteActual.OrdenSecuencia);

            var elegible = siguienteInmediato is not null && siguienteInmediato.Estado == EstadoPeriodo.Programado
                ? siguienteInmediato
                : null;

            return (vigenteActual, elegible);
        }

        var maxOrdenCerrado = ordenados
            .Where(p => p.Estado == EstadoPeriodo.Finalizado)
            .Select(p => (int?)p.OrdenSecuencia)
            .Max() ?? 0;

        var siguienteInicial = ordenados
            .FirstOrDefault(p => p.OrdenSecuencia > maxOrdenCerrado);

        var elegibleInicial = siguienteInicial is not null && siguienteInicial.Estado == EstadoPeriodo.Programado
            ? siguienteInicial
            : null;

        return (null, elegibleInicial);
    }

    public static PeriodoAcademico? ValidarActivacionSecuencial(
        PeriodoAcademico objetivo,
        IReadOnlyCollection<PeriodoAcademico> todosLosPeriodos)
    {
        ArgumentNullException.ThrowIfNull(objetivo);
        ArgumentNullException.ThrowIfNull(todosLosPeriodos);

        if (objetivo.Estado != EstadoPeriodo.Programado)
        {
            throw new TransicionPeriodoInvalidaException(
                $"El periodo académico '{objetivo.Codigo}' se encuentra en estado {objetivo.Estado.ACodigo()} y no puede activarse.");
        }

        var (vigenteActual, siguienteElegible) = DeterminarSiguienteProgramadoElegible(todosLosPeriodos);

        if (siguienteElegible is null || siguienteElegible.Id != objetivo.Id)
        {
            var mensajeDetalle = siguienteElegible is null
                ? $"No existe un periodo PROGRAMADO elegible para activación inmediata respecto al periodo '{objetivo.Codigo}'."
                : $"Solo puede activarse el siguiente periodo PROGRAMADO inmediato '{siguienteElegible.Codigo}' (orden {siguienteElegible.OrdenSecuencia}); no se permite activar '{objetivo.Codigo}' (orden {objetivo.OrdenSecuencia}).";

            throw new TransicionPeriodoInvalidaException(mensajeDetalle);
        }

        return vigenteActual;
    }

    public static (bool RequiereAlerta, int DiasTranscurridos) CalcularAlertaPreventiva(
        PeriodoAcademico? siguienteElegible,
        DateOnly fechaLocalCaracas)
    {
        if (siguienteElegible is null || fechaLocalCaracas < siguienteElegible.FechaInicio)
        {
            return (false, 0);
        }

        return (true, fechaLocalCaracas.DayNumber - siguienteElegible.FechaInicio.DayNumber);
    }
}
