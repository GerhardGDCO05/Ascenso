using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.Entidades;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Evaluaciones.Servicios;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Servicio de dominio ServicioCalculoPuntajeEvaluacion — normalización, ponderación y redondeo.
public sealed class ServicioCalculoPuntajeEvaluacionTests
{
    private static readonly DateTimeOffset _fechaOperacion =
        new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    private static CalificacionCriterio CrearCalificacion(CriterioEvaluacion criterio, decimal puntaje)
        => CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            new DatosCalificacionCriterio(criterio.Id, puntaje, null),
            _fechaOperacion,
            UuidV7.Nuevo());

    // HU 8.1 (RF-08 / RN-POS-05): Todos los criterios en su puntaje mínimo producen exactamente 0.00.
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConTodosLosCriteriosEnMinimo_RetornaCeroExacto()
    {
        // Arrange
        var (rubrica, c1, c2, c3) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new[]
        {
            CrearCalificacion(c1, 0.00m),
            CrearCalificacion(c2, 1.00m),
            CrearCalificacion(c3, 0.00m)
        };

        // Act
        var total = ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        total.Should().Be(0.00m);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Todos los criterios en su puntaje máximo producen exactamente 100.00.
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConTodosLosCriteriosEnMaximo_RetornaCienExacto()
    {
        // Arrange
        var (rubrica, c1, c2, c3) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new[]
        {
            CrearCalificacion(c1, 10.00m),
            CrearCalificacion(c2, 5.00m),
            CrearCalificacion(c3, 20.00m)
        };

        // Act
        var total = ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        total.Should().Be(100.00m);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Con pesos fraccionarios y rangos distintos normaliza a [0,100] y pondera exactamente (68.33).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConPesosFraccionariosYRangosDistintos_Retorna68Punto33()
    {
        // Arrange
        // c1 [0,10] peso 33.33, puntaje 8 => 80% => 26.664
        // c2 [1,5]  peso 33.33, puntaje 3 => 50% => 16.665
        // c3 [0,20] peso 33.34, puntaje 15 => 75% => 25.005
        // Total = 68.334 => 68.33
        var (rubrica, c1, c2, c3) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new[]
        {
            CrearCalificacion(c1, 8.00m),
            CrearCalificacion(c2, 3.00m),
            CrearCalificacion(c3, 15.00m)
        };

        // Act
        var total = ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        total.Should().Be(68.33m);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un punto medio exacto (0.505) redondea hacia afuera (AwayFromZero = 0.51).
    [Fact]
    public void CalcularPuntajeTotalPonderado_EnPuntoMedioExacto_RedondeaAwayFromZeroA0Punto51()
    {
        // Arrange
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(UuidV7.Nuevo(), UuidV7.Nuevo(), "Rúbrica Redondeo", _fechaOperacion, autor);
        var c1 = rubrica.AgregarCriterio("C1", "Desc 1", 50.00m, 0.00m, 100.00m, _fechaOperacion.AddMinutes(1), autor);
        var c2 = rubrica.AgregarCriterio("C2", "Desc 2", 50.00m, 0.00m, 100.00m, _fechaOperacion.AddMinutes(2), autor);
        rubrica.Publicar(_fechaOperacion.AddMinutes(3), autor);

        var calificaciones = new[]
        {
            CrearCalificacion(c1, 1.01m),
            CrearCalificacion(c2, 0.00m)
        };

        // Act
        var total = ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        total.Should().Be(0.51m);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Una rúbrica sin criterios configurados es rechazada con EVALUACION_INVALIDA (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConRubricaSinCriterios_LanzaEvaluacionInvalida()
    {
        // Arrange
        var rubricaSinCriterios = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubricaSinCriterios, []);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un elemento nulo dentro de las calificaciones es rechazado con EVALUACION_INVALIDA (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConElementoNuloEnCalificaciones_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (rubrica, c1, _, _) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new CalificacionCriterio[]
        {
            CrearCalificacion(c1, 5.00m),
            null!
        };

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Faltar criterios por calificar lanza EVALUACION_INCOMPLETA (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_CuandoFaltanCriterios_LanzaEvaluacionIncompleta()
    {
        // Arrange
        var (rubrica, c1, _, _) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new[] { CrearCalificacion(c1, 7.50m) };

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        accion.Should().Throw<EvaluacionIncompletaException>()
            .Which.Should().Match<EvaluacionIncompletaException>(ex =>
                ex.Codigo == EvaluacionIncompletaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Incluir una calificación de un criterio ajeno a la rúbrica lanza CRITERIO_NO_PERTENECE_A_RUBRICA (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConCriterioAjenoARubrica_LanzaCriterioNoPerteneceARubrica()
    {
        // Arrange
        var (rubrica, c1, c2, c3) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var criterioAjeno = CriterioEvaluacion.Crear(
            UuidV7.Nuevo(),
            "Ajeno",
            "Criterio externo",
            100.00m,
            0.00m,
            10.00m,
            1,
            _fechaOperacion,
            UuidV7.Nuevo());
        var calificaciones = new[]
        {
            CrearCalificacion(c1, 5.00m),
            CrearCalificacion(c2, 3.00m),
            CrearCalificacion(c3, 10.00m),
            CrearCalificacion(criterioAjeno, 5.00m)
        };

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        accion.Should().Throw<CriterioNoPerteneceARubricaException>()
            .Which.Should().Match<CriterioNoPerteneceARubricaException>(ex =>
                ex.Codigo == CriterioNoPerteneceARubricaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Duplicar calificaciones para un mismo criterio lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConCriteriosDuplicados_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (rubrica, c1, c2, c3) = EvaluacionMother.RubricaTresCriteriosPublicada();
        var calificaciones = new[]
        {
            CrearCalificacion(c1, 5.00m),
            CrearCalificacion(c1, 6.00m),
            CrearCalificacion(c2, 3.00m),
            CrearCalificacion(c3, 10.00m)
        };

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Una calificación cuyo puntaje queda fuera del rango vigente del criterio lanza PUNTAJE_FUERA_DE_RANGO (422).
    [Fact]
    public void CalcularPuntajeTotalPonderado_ConPuntajeFueraDelRangoDelCriterio_LanzaPuntajeFueraDeRango()
    {
        // Arrange (criterio editado en borrador antes de publicar para simular puntaje inconsistente sin reflexión)
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(UuidV7.Nuevo(), UuidV7.Nuevo(), "Rúbrica Rango", _fechaOperacion, autor);
        var c1 = rubrica.AgregarCriterio("C1", "Desc 1", 50.00m, 0.00m, 10.00m, _fechaOperacion.AddMinutes(1), autor);
        var c2 = rubrica.AgregarCriterio("C2", "Desc 2", 50.00m, 0.00m, 10.00m, _fechaOperacion.AddMinutes(2), autor);
        var calificacionFueraDeRango = CrearCalificacion(c2, 8.00m);
        rubrica.EditarCriterio(c2.Id, "C2", "Desc 2", 50.00m, 1.00m, 5.00m, _fechaOperacion.AddMinutes(3), autor);
        rubrica.Publicar(_fechaOperacion.AddMinutes(4), autor);

        var calificaciones = new[]
        {
            CrearCalificacion(c1, 5.00m),
            calificacionFueraDeRango
        };

        // Act
        var accion = () => ServicioCalculoPuntajeEvaluacion.CalcularPuntajeTotalPonderado(rubrica, calificaciones);

        // Assert
        accion.Should().Throw<PuntajeFueraDeRangoException>()
            .Which.Should().Match<PuntajeFueraDeRangoException>(ex =>
                ex.Codigo == PuntajeFueraDeRangoException.CodigoError && ex.EstadoHttp == 422);
    }
}
