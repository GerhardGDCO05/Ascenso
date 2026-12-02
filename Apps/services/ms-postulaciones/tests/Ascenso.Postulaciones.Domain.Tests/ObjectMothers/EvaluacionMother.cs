using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="Evaluacion"/> en borrador o enviada definitiva.
/// </summary>
public static class EvaluacionMother
{
    public static readonly DateTimeOffset FechaEvaluacionPorDefecto =
        new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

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

        var asignacionBase = asignacion;
        var evaluacion = Evaluacion.CrearBorrador(
            asignacionBase,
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
