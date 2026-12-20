using Ascenso.Postulaciones.Application.Interfaces;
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
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="ResultadoConsolidadoRanking"/>
/// y colaboradores de dominio en los estados clave de consolidación y ranking (RF-09).
/// </summary>
public static class ResultadoConsolidadoMother
{
    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaConsolidacionPorDefecto =
        new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaLimitePorDefecto =
        new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    public static readonly DateTimeOffset InicioRevisionPorDefecto =
        new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset CierreRevisionPorDefecto =
        new(2026, 11, 20, 23, 59, 59, TimeSpan.Zero);

    public static IUsuarioActual UsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    public static IUsuarioActual UsuarioNoAutenticado()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        usuario.UsuarioId.Returns(Guid.Empty);
        return usuario;
    }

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

    public static ResultadoConsolidadoRanking ProvisionalConDiscrepancia(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 80.00m,
        decimal diferencia = 25.00m,
        DateTimeOffset? fechaConsolidacion = null)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: puntajeConsolidado,
            diferenciaEntreEvaluadores: diferencia,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: true);

        return ResultadoConsolidadoRanking.Crear(
            calculo,
            fechaConsolidacion ?? FechaConsolidacionPorDefecto,
            UsuarioSistema.Id);
    }

    public static ResultadoConsolidadoRanking ProvisionalConDiscrepanciaRevisada(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 80.00m,
        string comentario = "Revisión previa registrada por coordinación.",
        DateTimeOffset? fechaConsolidacion = null,
        Guid? revisorId = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = ProvisionalConDiscrepancia(convocatoriaId, postulacionId, puntajeConsolidado, fechaConsolidacion: fecha);
        resultado.MarcarDiscrepanciaRevisada(comentario, fecha.AddHours(1), revisorId ?? UuidV7.Nuevo());
        return resultado;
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

    public static ResultadoConsolidadoRanking ConfirmadoConDetalle(
        Guid? convocatoriaId = null,
        Guid? postulacionId = null,
        decimal puntajeConsolidado = 85.00m,
        int posicionRanking = 1,
        decimal montoEstimadoBeca = 1500.00m,
        ClasificacionRanking clasificacion = ClasificacionRanking.DentroDeCupo,
        bool conDiscrepancia = false,
        DateTimeOffset? fechaConsolidacion = null,
        DateTimeOffset? fechaConfirmacion = null,
        Guid? confirmadorId = null)
    {
        var fecha = fechaConsolidacion ?? FechaConsolidacionPorDefecto;
        var resultado = conDiscrepancia
            ? ProvisionalConDiscrepancia(convocatoriaId, postulacionId, puntajeConsolidado, fechaConsolidacion: fecha)
            : Provisional(convocatoriaId, postulacionId, puntajeConsolidado, fechaConsolidacion: fecha);

        resultado.ConfirmarRanking(
            posicionRanking,
            montoEstimadoBeca,
            clasificacion,
            fechaConfirmacion ?? fecha.AddHours(2),
            confirmadorId ?? UuidV7.Nuevo());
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

    public static DisponibilidadProgramaRanking Disponibilidad(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        int cuposAsignados = 2,
        int cuposPrograma = 2,
        decimal presupuestoBruto = 10000.00m,
        decimal renovaciones = 0.00m,
        string moneda = "USD")
        => new(
            convocatoriaId ?? UuidV7.Nuevo(),
            programaBecaId ?? UuidV7.Nuevo(),
            cuposAsignados,
            cuposPrograma,
            presupuestoBruto,
            renovaciones,
            moneda);

    public static AutorizacionExcepcionEvaluadorUnico ExcepcionEvaluadorUnico(
        Guid postulacionId,
        string justificacion = "Único evaluador especializado disponible en la institución.",
        Guid? autorizadorId = null,
        DateTimeOffset? fecha = null)
        => AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            justificacion,
            fecha ?? FechaConsolidacionPorDefecto.AddHours(-1),
            autorizadorId ?? UuidV7.Nuevo(),
            UuidV7.Nuevo());

    public static (AsignacionEvaluacion Asignacion, Evaluacion Evaluacion) EvaluacionCompleta(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntaje,
        Guid? evaluadorId = null,
        DateTimeOffset? fechaEnvio = null,
        string? comentarios = null)
    {
        var evalId = evaluadorId ?? UuidV7.Nuevo();
        var envio = fechaEnvio ?? FechaBase.AddDays(4);
        var (rubrica, criterio) = CrearRubricaEscalaCien(convocatoriaId);
        var asignacion = CrearAsignacion(convocatoriaId, postulacionId, evalId, EstadoAsignacionEvaluacion.EnProgreso);

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, null)],
            comentarios,
            FechaBase.AddDays(3),
            evalId);

        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, envio, evalId);
        asignacion.CompletarEvaluacion(envio, evalId);

        return (asignacion, evaluacion);
    }

    public static Evaluacion EvaluacionBorrador(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntaje,
        Guid? evaluadorId = null)
    {
        var evalId = evaluadorId ?? UuidV7.Nuevo();
        var (rubrica, criterio) = CrearRubricaEscalaCien(convocatoriaId);
        var asignacion = CrearAsignacion(convocatoriaId, postulacionId, evalId, EstadoAsignacionEvaluacion.EnProgreso);

        return Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, null)],
            null,
            FechaBase.AddDays(3),
            evalId);
    }

    public static Evaluacion EvaluacionInvalidada(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntaje,
        Guid? evaluadorId = null,
        DateTimeOffset? fechaEnvio = null)
    {
        var evalId = evaluadorId ?? UuidV7.Nuevo();
        var (_, evaluacion) = EvaluacionCompleta(convocatoriaId, postulacionId, puntaje, evalId, fechaEnvio);
        evaluacion.InvalidarPorConflicto(
            "Conflicto de interés declarado con posterioridad a la evaluación.",
            (fechaEnvio ?? FechaBase.AddDays(4)).AddHours(2),
            evalId);
        return evaluacion;
    }

    public static AsignacionEvaluacion AsignacionPendienteOEnProgreso(
        Guid convocatoriaId,
        Guid postulacionId,
        EstadoAsignacionEvaluacion estado,
        Guid? evaluadorId = null)
        => CrearAsignacion(convocatoriaId, postulacionId, evaluadorId ?? UuidV7.Nuevo(), estado);

    private static AsignacionEvaluacion CrearAsignacion(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid evaluadorId,
        EstadoAsignacionEvaluacion estado)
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

        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionId,
            FechaBase.AddDays(2),
            FechaLimitePorDefecto,
            coordinadorId);

        if (estado == EstadoAsignacionEvaluacion.EnProgreso)
        {
            asignacion.IniciarEvaluacion(FechaBase.AddDays(3), evaluadorId);
        }

        return asignacion;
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
            "Global",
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
