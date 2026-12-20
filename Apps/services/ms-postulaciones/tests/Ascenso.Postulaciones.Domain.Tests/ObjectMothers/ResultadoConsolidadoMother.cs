using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="ResultadoConsolidadoRanking"/>
/// y sus colaboradores de dominio en escenarios de consolidación y ranking (RF-09).
/// </summary>
public static class ResultadoConsolidadoMother
{
    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaConsolidacionPorDefecto =
        new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaLimitePorDefecto =
        new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    public static ResultadoCalculoConsolidacion CalculoMultiEvaluador(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 85.00m,
        decimal diferencia = 10.00m,
        decimal umbral = 20.00m,
        bool? alerta = null,
        int cantidadEvaluaciones = 2)
        => new(
            convocatoriaId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: cantidadEvaluaciones,
            puntajeConsolidado: puntaje,
            diferenciaEntreEvaluadores: diferencia,
            umbralDiscrepanciaAplicado: umbral,
            alertaDiscrepancia: alerta ?? diferencia > umbral);

    public static ResultadoCalculoConsolidacion CalculoConExcepcionEvaluadorUnico(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 88.50m,
        string justificacion = "Un único especialista disponible para el área.",
        Guid? autorizadorId = null,
        decimal umbral = 20.00m)
        => new(
            convocatoriaId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            excepcionEvaluadorUnico: true,
            justificacionEvaluadorUnico: justificacion,
            autorizadorExcepcionId: autorizadorId ?? UuidV7.Nuevo(),
            cantidadEvaluacionesValidas: 1,
            puntajeConsolidado: puntaje,
            diferenciaEntreEvaluadores: 0.00m,
            umbralDiscrepanciaAplicado: umbral,
            alertaDiscrepancia: false);

    public static ResultadoConsolidadoRanking Provisional(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 85.00m,
        decimal diferencia = 10.00m,
        bool? alerta = null,
        int cantidadEvaluaciones = 2,
        DateTimeOffset? fechaConsolidacion = null)
        => ResultadoConsolidadoRanking.Crear(
            CalculoMultiEvaluador(
                convocatoriaId,
                postulacionId,
                puntaje,
                diferencia,
                alerta: alerta,
                cantidadEvaluaciones: cantidadEvaluaciones),
            fechaConsolidacion ?? FechaConsolidacionPorDefecto,
            UsuarioSistema.Id);

    public static ResultadoConsolidadoRanking ProvisionalConDiscrepancia(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 75.00m,
        decimal diferencia = 25.00m,
        DateTimeOffset? fechaConsolidacion = null)
        => Provisional(
            convocatoriaId,
            postulacionId,
            puntaje,
            diferencia,
            alerta: true,
            fechaConsolidacion: fechaConsolidacion);

    public static ResultadoConsolidadoRanking ProvisionalConDiscrepanciaRevisada(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 75.00m,
        decimal diferencia = 25.00m,
        string comentario = "Revisión confirmada tras contrastar las rúbricas de ambos evaluadores.",
        DateTimeOffset? fechaConsolidacion = null,
        Guid? revisorId = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = ProvisionalConDiscrepancia(convocatoriaId, postulacionId, puntaje, diferencia, fecha);
        resultado.MarcarDiscrepanciaRevisada(
            comentario,
            fecha.AddMinutes(30),
            revisorId ?? UuidV7.Nuevo());
        return resultado;
    }

    public static ResultadoConsolidadoRanking Confirmado(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntaje = 90.00m,
        int posicionRanking = 1,
        decimal montoEstimadoBeca = 1500.00m,
        ClasificacionRanking clasificacion = ClasificacionRanking.DentroDeCupo,
        bool conDiscrepancia = false,
        DateTimeOffset? fechaConsolidacion = null,
        Guid? confirmadorId = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = Provisional(
            convocatoriaId,
            postulacionId,
            puntaje,
            diferencia: conDiscrepancia ? 24.00m : 8.00m,
            alerta: conDiscrepancia,
            fechaConsolidacion: fecha);

        resultado.ConfirmarRanking(
            posicionRanking,
            montoEstimadoBeca,
            clasificacion,
            fecha.AddHours(2),
            confirmadorId ?? UuidV7.Nuevo());
        return resultado;
    }

    public static DisponibilidadProgramaRanking Disponibilidad(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        int cuposAsignados = 3,
        int cuposPrograma = 3,
        decimal presupuestoBruto = 10000.00m,
        decimal comprometidoRenovaciones = 0.00m,
        string moneda = "USD")
        => new(
            convocatoriaId ?? UuidV7.Nuevo(),
            programaBecaId ?? UuidV7.Nuevo(),
            cuposAsignados,
            cuposPrograma,
            presupuestoBruto,
            comprometidoRenovaciones,
            moneda);

    public static ElementoRankingEvaluado ElementoRanking(
        Guid? resultadoConsolidadoId = null,
        Guid? postulacionId = null,
        int posicionRanking = 1,
        decimal puntajeConsolidado = 90.00m,
        decimal montoEstimadoBeca = 1500.00m,
        ClasificacionRanking clasificacion = ClasificacionRanking.DentroDeCupo,
        bool empatadoEnLineaDeCorte = false,
        bool alertaDiscrepancia = false,
        bool discrepanciaRevisada = false,
        bool afectaAdvertenciaDiscrepanciaEnCorte = false,
        bool excepcionEvaluadorUnico = false,
        DateTimeOffset? fechaConsolidacion = null)
        => new(
            resultadoConsolidadoId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            posicionRanking,
            puntajeConsolidado,
            montoEstimadoBeca,
            clasificacion,
            empatadoEnLineaDeCorte,
            alertaDiscrepancia,
            discrepanciaRevisada,
            afectaAdvertenciaDiscrepanciaEnCorte,
            excepcionEvaluadorUnico,
            fechaConsolidacion ?? FechaConsolidacionPorDefecto);

    public static AutorizacionExcepcionEvaluadorUnico ExcepcionEvaluadorUnico(
        Guid postulacionId,
        string justificacion = "Solo existe un especialista disponible para evaluar el área específica.",
        Guid? autorizadorId = null,
        DateTimeOffset? fecha = null)
        => AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            justificacion,
            fecha ?? FechaBase.AddDays(3),
            autorizadorId ?? UuidV7.Nuevo(),
            UuidV7.Nuevo());

    public static Evaluacion EvaluacionDefinitiva(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid evaluadorId,
        decimal puntaje)
    {
        var (rubrica, criterio) = CrearRubricaEscalaCien(convocatoriaId);
        var asignacion = CrearAsignacion(convocatoriaId, postulacionId, evaluadorId);

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, null)],
            null,
            FechaBase.AddDays(5),
            evaluadorId);

        evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            FechaBase.AddDays(6),
            evaluadorId);

        return evaluacion;
    }

    public static Evaluacion EvaluacionBorrador(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid evaluadorId,
        decimal puntaje)
    {
        var (rubrica, criterio) = CrearRubricaEscalaCien(convocatoriaId);
        var asignacion = CrearAsignacion(convocatoriaId, postulacionId, evaluadorId);

        return Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, null)],
            null,
            FechaBase.AddDays(5),
            evaluadorId);
    }

    public static Evaluacion EvaluacionInvalidada(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid evaluadorId,
        decimal puntaje)
    {
        var evaluacion = EvaluacionDefinitiva(convocatoriaId, postulacionId, evaluadorId, puntaje);
        evaluacion.InvalidarPorConflicto(
            "Conflicto de interés declarado con posterioridad a la evaluación.",
            FechaBase.AddDays(7),
            evaluadorId);
        return evaluacion;
    }

    private static AsignacionEvaluacion CrearAsignacion(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid evaluadorId)
    {
        var coordinadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Comité Consolidación 2026-II",
            UuidV7.Nuevo(),
            FechaBase,
            coordinadorId);

        var miembro = comite.AgregarMiembro(
            evaluadorId,
            TipoEvaluador.Externo,
            FechaBase.AddDays(1),
            coordinadorId);

        return AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionId,
            FechaBase.AddDays(2),
            FechaLimitePorDefecto,
            coordinadorId);
    }

    private static (RubricaEvaluacion Rubrica, CriterioEvaluacion Criterio) CrearRubricaEscalaCien(
        Guid convocatoriaId)
    {
        var coordinadorId = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Rúbrica Escala 100",
            FechaBase,
            coordinadorId);

        var criterio = rubrica.AgregarCriterio(
            "Evaluación integral",
            "Puntaje global normalizado",
            100.00m,
            0.00m,
            100.00m,
            FechaBase.AddMinutes(1),
            coordinadorId);

        rubrica.Publicar(FechaBase.AddMinutes(2), coordinadorId);
        return (rubrica, criterio);
    }
}
