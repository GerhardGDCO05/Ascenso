using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="ResultadoConsolidadoRanking"/>
/// en los estados clave del proceso de consolidación.
/// </summary>
public static class ResultadoConsolidadoMother
{
    public static readonly DateTimeOffset FechaConsolidacionPorDefecto =
        new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    public static ResultadoConsolidadoRanking Provisional(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 85.00m,
        int cantidadEvaluacionesValidas = 2,
        DateTimeOffset? fechaConsolidacion = null)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: cantidadEvaluacionesValidas,
            puntajeConsolidado: puntajeConsolidado,
            diferenciaEntreEvaluadores: 10.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        return ResultadoConsolidadoRanking.Crear(
            calculo,
            fechaConsolidacion ?? FechaConsolidacionPorDefecto,
            UsuarioSistema.Id);
    }

    public static ResultadoConsolidadoRanking Confirmado(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 85.00m,
        DateTimeOffset? fechaConsolidacion = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = Provisional(convocatoriaId, postulacionId, puntajeConsolidado, fechaConsolidacion: fecha);
        resultado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            ClasificacionRanking.DentroDeCupo,
            fecha.AddHours(2),
            UuidV7.Nuevo());
        return resultado;
    }

    public static ResultadoConsolidadoRanking ProvisionalConCasoLimite(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 85.00m,
        DateTimeOffset? fechaConsolidacion = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = Provisional(convocatoriaId, postulacionId, puntajeConsolidado, fechaConsolidacion: fecha);
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            "Prioridad académica demostrada en trayectoria universitaria.",
            fecha.AddHours(1),
            UuidV7.Nuevo());
        return resultado;
    }
}
