using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.Entidades;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Entidad CalificacionCriterio — creación y actualización dentro del rango de cada criterio.
public sealed class CalificacionCriterioTests
{
    private static readonly DateTimeOffset _fechaCreacion =
        new(2026, 11, 25, 10, 0, 0, TimeSpan.FromHours(-4));

    private static CriterioEvaluacion CrearCriterio(decimal puntajeMinimo, decimal puntajeMaximo)
        => CriterioEvaluacion.Crear(
            UuidV7.Nuevo(),
            "Mérito académico",
            "Evaluación del historial académico",
            50.00m,
            puntajeMinimo,
            puntajeMaximo,
            1,
            _fechaCreacion.AddDays(-5),
            UuidV7.Nuevo());

    // HU 8.1 (RF-08 / RN-POS-05): Crear calificación en límites exactos o interior del rango registra auditoría UTC.
    [Theory]
    [InlineData(1.00)]
    [InlineData(5.55)]
    [InlineData(10.00)]
    public void Crear_ConPuntajeDentroDeRangoOLimitesExactos_CreaCalificacionConAuditoriaUtc(
        decimal puntaje)
    {
        // Arrange
        var evaluacionId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var criterio = CrearCriterio(1.00m, 10.00m);
        var datos = new DatosCalificacionCriterio(criterio.Id, puntaje, "  Observación técnica. ");

        // Act
        var calificacion = CalificacionCriterio.Crear(
            evaluacionId,
            criterio,
            datos,
            _fechaCreacion,
            evaluadorId);

        // Assert
        calificacion.Should().BeAssignableTo<EntidadAuditable>();
        calificacion.Id.Should().NotBe(Guid.Empty);
        calificacion.EvaluacionId.Should().Be(evaluacionId);
        calificacion.CriterioEvaluacionId.Should().Be(criterio.Id);
        calificacion.PuntajeAsignado.Should().Be(puntaje);
        calificacion.Comentario.Should().Be("Observación técnica.");
        calificacion.FechaCreacion.Should().Be(new DateTimeOffset(2026, 11, 25, 14, 0, 0, TimeSpan.Zero));
        calificacion.UsuarioCreacionId.Should().Be(evaluadorId);
        calificacion.Version.Should().Be(1);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Crear calificación fuera del rango del criterio lanza PUNTAJE_FUERA_DE_RANGO (422).
    [Theory]
    [InlineData(0.99)]
    [InlineData(10.01)]
    [InlineData(-1.00)]
    public void Crear_ConPuntajeFueraDeRango_LanzaPuntajeFueraDeRango(decimal puntajeInvalido)
    {
        // Arrange
        var criterio = CrearCriterio(1.00m, 10.00m);
        var datos = new DatosCalificacionCriterio(criterio.Id, puntajeInvalido, null);

        // Act
        var accion = () => CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            datos,
            _fechaCreacion,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<PuntajeFueraDeRangoException>()
            .Which.Should().Match<PuntajeFueraDeRangoException>(ex =>
                ex.Codigo == PuntajeFueraDeRangoException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Crear calificación con datos de otro criterio lanza CRITERIO_NO_PERTENECE_A_RUBRICA (422).
    [Fact]
    public void Crear_ConDatosDeOtroCriterio_LanzaCriterioNoPerteneceARubrica()
    {
        // Arrange
        var criterio = CrearCriterio(0.00m, 20.00m);
        var datosOtroCriterio = new DatosCalificacionCriterio(UuidV7.Nuevo(), 10.00m, null);

        // Act
        var accion = () => CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            datosOtroCriterio,
            _fechaCreacion,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<CriterioNoPerteneceARubricaException>()
            .Which.Should().Match<CriterioNoPerteneceARubricaException>(ex =>
                ex.Codigo == CriterioNoPerteneceARubricaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Crear calificación con evaluacionId vacío lanza ArgumentException.
    [Fact]
    public void Crear_ConEvaluacionIdVacio_LanzaArgumentException()
    {
        // Arrange
        var criterio = CrearCriterio(0.00m, 20.00m);
        var datos = new DatosCalificacionCriterio(criterio.Id, 10.00m, null);

        // Act
        var accion = () => CalificacionCriterio.Crear(
            Guid.Empty,
            criterio,
            datos,
            _fechaCreacion,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 (RF-08 / RN-POS-05): Actualizar dentro de rango actualiza puntaje, comentario, versión y auditoría.
    [Fact]
    public void Actualizar_ConPuntajeValido_ActualizaEstadoYVersion()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var criterio = CrearCriterio(0.00m, 20.00m);
        var calificacion = CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            new DatosCalificacionCriterio(criterio.Id, 12.00m, "Inicial"),
            _fechaCreacion,
            evaluadorId);
        var fechaModificacion = _fechaCreacion.AddHours(2);

        // Act
        calificacion.Actualizar(
            criterio,
            new DatosCalificacionCriterio(criterio.Id, 20.00m, "  Actualizado  "),
            fechaModificacion,
            evaluadorId);

        // Assert
        calificacion.PuntajeAsignado.Should().Be(20.00m);
        calificacion.Comentario.Should().Be("Actualizado");
        calificacion.Version.Should().Be(2);
        calificacion.FechaUltimaModificacion.Should().Be(new DateTimeOffset(2026, 11, 25, 16, 0, 0, TimeSpan.Zero));
        calificacion.UsuarioModificacionId.Should().Be(evaluadorId);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Actualizar fuera de rango rechaza con 422 sin mutar puntaje, comentario ni versión.
    [Fact]
    public void Actualizar_ConPuntajeFueraDeRango_LanzaExcepcionYSinMutarEstado()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var criterio = CrearCriterio(0.00m, 20.00m);
        var calificacion = CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            new DatosCalificacionCriterio(criterio.Id, 15.00m, "Original"),
            _fechaCreacion,
            evaluadorId);

        // Act
        var accion = () => calificacion.Actualizar(
            criterio,
            new DatosCalificacionCriterio(criterio.Id, 20.01m, "Nuevo"),
            _fechaCreacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<PuntajeFueraDeRangoException>()
            .Which.Should().Match<PuntajeFueraDeRangoException>(ex =>
                ex.Codigo == PuntajeFueraDeRangoException.CodigoError && ex.EstadoHttp == 422);
        calificacion.PuntajeAsignado.Should().Be(15.00m);
        calificacion.Comentario.Should().Be("Original");
        calificacion.Version.Should().Be(1);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Actualizar con un criterio distinto al de la calificación lanza CRITERIO_NO_PERTENECE_A_RUBRICA.
    [Fact]
    public void Actualizar_ConCriterioIncompatible_LanzaCriterioNoPerteneceARubricaYSinMutar()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var criterio = CrearCriterio(0.00m, 20.00m);
        var otroCriterio = CrearCriterio(0.00m, 20.00m);
        var calificacion = CalificacionCriterio.Crear(
            UuidV7.Nuevo(),
            criterio,
            new DatosCalificacionCriterio(criterio.Id, 15.00m, "Original"),
            _fechaCreacion,
            evaluadorId);

        // Act
        var accion = () => calificacion.Actualizar(
            otroCriterio,
            new DatosCalificacionCriterio(otroCriterio.Id, 12.00m, "Otro"),
            _fechaCreacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<CriterioNoPerteneceARubricaException>();
        calificacion.PuntajeAsignado.Should().Be(15.00m);
        calificacion.Version.Should().Be(1);
    }
}
