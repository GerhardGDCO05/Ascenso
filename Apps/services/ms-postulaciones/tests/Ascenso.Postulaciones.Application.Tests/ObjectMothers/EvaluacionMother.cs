using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="Evaluacion"/> y sus colaboradores en pruebas de aplicación.
/// </summary>
public static class EvaluacionMother
{
    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaEvaluacionPorDefecto =
        new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset InicioVentanaPorDefecto =
        new(2026, 11, 20, 4, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset CierreVentanaPorDefecto =
        new(2026, 11, 30, 3, 59, 59, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaLimitePorDefecto =
        new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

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

    public static IUnitOfWork UnitOfWorkTransaccional()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>()));
        return uow;
    }

    public static IConvocatoriaEvaluacionClient ClienteConvocatoriaConVentana(
        VentanaRevisionConvocatoria? ventana)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ventana);
        return cliente;
    }

    public static VentanaRevisionConvocatoria VentanaAbierta(
        Guid convocatoriaId,
        EstadoConvocatoriaExterna estado = EstadoConvocatoriaExterna.Publicada,
        DateTimeOffset? inicio = null,
        DateTimeOffset? cierre = null)
        => new(
            convocatoriaId,
            estado,
            inicio ?? InicioVentanaPorDefecto,
            cierre ?? CierreVentanaPorDefecto);

    public static (
        ComiteEvaluador Comite,
        AsignacionEvaluacion Asignacion,
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio1,
        CriterioEvaluacion Criterio2,
        Guid EvaluadorId) EscenarioEvaluable(
        bool rubricaBloqueada = false,
        DateTimeOffset? fechaLimite = null)
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Excelencia 2026",
            jefaturaId,
            FechaBase,
            coordinadorId);

        var miembro = comite.AgregarMiembro(
            evaluadorId,
            TipoEvaluador.Externo,
            FechaBase.AddMinutes(5),
            coordinadorId);

        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionId,
            FechaBase.AddMinutes(10),
            fechaLimite ?? FechaLimitePorDefecto,
            coordinadorId);

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Excelencia 2026",
            FechaBase,
            coordinadorId);

        var c1 = rubrica.AgregarCriterio("Mérito académico", "Promedio ponderado", 60.00m, 0.00m, 20.00m, FechaBase.AddMinutes(1), coordinadorId);
        var c2 = rubrica.AgregarCriterio("Impacto social", "Trayectoria comunitaria", 40.00m, 0.00m, 10.00m, FechaBase.AddMinutes(2), coordinadorId);
        rubrica.Publicar(FechaBase.AddMinutes(3), coordinadorId);

        if (rubricaBloqueada)
        {
            rubrica.Bloquear(MotivoBloqueoRubrica.PrimeraCalificacion, FechaBase.AddMinutes(4), UsuarioSistema.Id);
        }

        return (comite, asignacion, rubrica, c1, c2, evaluadorId);
    }

    public static (
        ComiteEvaluador Comite,
        AsignacionEvaluacion Asignacion,
        RubricaEvaluacion Rubrica,
        Evaluacion Evaluacion,
        Guid EvaluadorId) EscenarioConBorrador(
        bool completo = true,
        bool rubricaBloqueada = true,
        DateTimeOffset? fechaLimite = null)
    {
        var (comite, asignacion, rubrica, c1, c2, evaluadorId) = EscenarioEvaluable(
            rubricaBloqueada: false,
            fechaLimite: fechaLimite);

        DatosCalificacionCriterio[] calificaciones = completo
            ? [
                new DatosCalificacionCriterio(c1.Id, 15.00m, "C1"),
                new DatosCalificacionCriterio(c2.Id, 8.00m, "C2")
            ]
            : [new DatosCalificacionCriterio(c1.Id, 15.00m, "C1")];

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            calificaciones,
            "Borrador listo",
            FechaBase.AddDays(3),
            evaluadorId);
        asignacion.IniciarEvaluacion(FechaBase.AddDays(3), evaluadorId);

        if (rubricaBloqueada)
        {
            rubrica.Bloquear(MotivoBloqueoRubrica.PrimeraCalificacion, FechaBase.AddDays(3), UsuarioSistema.Id);
        }

        return (comite, asignacion, rubrica, evaluacion, evaluadorId);
    }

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
