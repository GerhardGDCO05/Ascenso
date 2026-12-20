using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="Evaluacion"/> y sus colaboradores de dominio.
/// </summary>
public static class EvaluacionMother
{
    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaEvaluacionPorDefecto =
        new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaLimitePorDefecto =
        new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    public static readonly DateTimeOffset InicioVentanaPorDefecto =
        new(2026, 11, 20, 4, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset CierreVentanaPorDefecto =
        new(2026, 11, 30, 3, 59, 59, TimeSpan.Zero);

    public static (
        AsignacionEvaluacion Asignacion,
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio1,
        CriterioEvaluacion Criterio2,
        Guid EvaluadorId) EscenarioConDosCriterios(
        EstadoAsignacionEvaluacion estadoAsignacion = EstadoAsignacionEvaluacion.Pendiente,
        EstadoRubrica estadoRubrica = EstadoRubrica.Publicada,
        DateTimeOffset? fechaLimite = null)
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var limite = fechaLimite ?? FechaLimitePorDefecto;

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Excelencia 2026-II",
            jefaturaId,
            FechaBase,
            coordinadorId);

        comite.AgregarMiembro(
            evaluadorId,
            TipoEvaluador.Externo,
            FechaBase.AddMinutes(5),
            coordinadorId);

        var asignacion = estadoAsignacion switch
        {
            EstadoAsignacionEvaluacion.Pendiente => AsignacionEvaluacionMother.Pendiente(
                comite, evaluadorId, fechaAsignacion: FechaBase.AddDays(1), fechaLimite: limite),
            EstadoAsignacionEvaluacion.EnProgreso => AsignacionEvaluacionMother.EnProgreso(
                comite, evaluadorId, fechaAsignacion: FechaBase.AddDays(1), fechaLimite: limite),
            EstadoAsignacionEvaluacion.Completada => AsignacionEvaluacionMother.Completada(
                comite, evaluadorId, fechaAsignacion: FechaBase.AddDays(1), fechaLimite: limite),
            EstadoAsignacionEvaluacion.ReasignadaPorConflicto => AsignacionEvaluacionMother.ReasignadaPorConflicto(
                comite, evaluadorId, fechaAsignacion: FechaBase.AddDays(1), fechaLimite: limite),
            _ => throw new ArgumentOutOfRangeException(nameof(estadoAsignacion), estadoAsignacion, null)
        };

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Excelencia 2026-II",
            FechaBase,
            coordinadorId);

        var c1 = rubrica.AgregarCriterio(
            "Mérito académico",
            "Promedio ponderado",
            60.00m,
            0.00m,
            20.00m,
            FechaBase.AddMinutes(1),
            coordinadorId);
        var c2 = rubrica.AgregarCriterio(
            "Impacto social",
            "Trayectoria comunitaria",
            40.00m,
            0.00m,
            10.00m,
            FechaBase.AddMinutes(2),
            coordinadorId);

        if (estadoRubrica != EstadoRubrica.Borrador)
        {
            rubrica.Publicar(FechaBase.AddMinutes(3), coordinadorId);
        }

        if (estadoRubrica == EstadoRubrica.Bloqueada)
        {
            rubrica.Bloquear(
                MotivoBloqueoRubrica.PrimeraCalificacion,
                FechaBase.AddMinutes(4),
                UsuarioSistema.Id);
        }

        return (asignacion, rubrica, c1, c2, evaluadorId);
    }

    public static (
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio1,
        CriterioEvaluacion Criterio2,
        CriterioEvaluacion Criterio3) RubricaTresCriteriosPublicada()
    {
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Rúbrica Excelencia 2026-II",
            FechaBase,
            autor);

        var c1 = rubrica.AgregarCriterio("Académico", "Historial académico", 33.33m, 0.00m, 10.00m, FechaBase.AddMinutes(1), autor);
        var c2 = rubrica.AgregarCriterio("Investigación", "Producción científica", 33.33m, 1.00m, 5.00m, FechaBase.AddMinutes(2), autor);
        var c3 = rubrica.AgregarCriterio("Impacto", "Servicio comunitario", 33.34m, 0.00m, 20.00m, FechaBase.AddMinutes(3), autor);
        rubrica.Publicar(FechaBase.AddMinutes(4), autor);

        return (rubrica, c1, c2, c3);
    }

    public static VentanaRevisionConvocatoria VentanaRevision(
        EstadoConvocatoriaExterna estado = EstadoConvocatoriaExterna.Publicada,
        Guid? convocatoriaId = null,
        DateTimeOffset? inicio = null,
        DateTimeOffset? cierre = null)
        => new(
            convocatoriaId ?? UuidV7.Nuevo(),
            estado,
            inicio ?? InicioVentanaPorDefecto,
            cierre ?? CierreVentanaPorDefecto);

    public static Evaluacion Borrador(
        AsignacionEvaluacion asignacion,
        decimal puntaje = 80.00m,
        DateTimeOffset? fechaCreacion = null)
    {
        ArgumentNullException.ThrowIfNull(asignacion);

        var fecha = fechaCreacion ?? FechaEvaluacionPorDefecto;
        var rubrica = CrearRubricaPublicada(asignacion.ConvocatoriaId, fecha.AddDays(-5));
        var criterio = rubrica.Criterios.First();

        return Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, "Evaluación preliminar del criterio.")],
            "Comentarios generales del borrador.",
            fecha,
            asignacion.UsuarioEvaluadorId);
    }

    public static Evaluacion EnviadaDefinitiva(
        AsignacionEvaluacion asignacion,
        decimal puntaje = 80.00m,
        DateTimeOffset? fechaEnvio = null)
    {
        ArgumentNullException.ThrowIfNull(asignacion);

        var fecha = fechaEnvio ?? FechaEvaluacionPorDefecto;
        var rubrica = CrearRubricaPublicada(asignacion.ConvocatoriaId, fecha.AddDays(-5));
        var criterio = rubrica.Criterios.First();

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, puntaje, "Calificación definitiva del criterio.")],
            "Comentarios generales definitivos.",
            fecha.AddMinutes(-30),
            asignacion.UsuarioEvaluadorId);

        evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            fecha,
            asignacion.UsuarioEvaluadorId);

        return evaluacion;
    }

    private static RubricaEvaluacion CrearRubricaPublicada(
        Guid convocatoriaId,
        DateTimeOffset fechaCreacion)
    {
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Rúbrica Estándar 2026",
            fechaCreacion,
            autor);

        rubrica.AgregarCriterio(
            "Mérito Académico",
            "Evaluación integral del desempeño académico del postulante.",
            100.00m,
            0.00m,
            100.00m,
            fechaCreacion.AddMinutes(5),
            autor);

        rubrica.Publicar(fechaCreacion.AddMinutes(10), autor);

        return rubrica;
    }
}
