using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1 / HU 8.2): Agregado raíz Evaluacion — ciclo de vida Borrador, EnviadaDefinitiva e InvalidadaPorConflicto.
public sealed class EvaluacionTests
{
    private static readonly DateTimeOffset _fechaOperacion =
        new(2026, 11, 25, 14, 0, 0, TimeSpan.Zero);

    // HU 8.1 (RF-08 / RN-POS-05): Crear borrador válido normaliza fechas a UTC, recorta comentarios y crea calificaciones hijas.
    [Fact]
    public void CrearBorrador_ConDatosValidosYOffsetRegional_CreaBorradorUtcYNormalizaComentarios()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var ahoraCaracas = new DateTimeOffset(2026, 11, 25, 14, 0, 0, TimeSpan.FromHours(-4));

        // Act
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 16.50m, "  Buen promedio. ")],
            "  Evaluación inicial en curso.  ",
            ahoraCaracas,
            evaluadorId);

        // Assert
        evaluacion.Should().BeAssignableTo<AggregateRoot>();
        evaluacion.Id.Should().NotBe(Guid.Empty);
        evaluacion.AsignacionEvaluacionId.Should().Be(asignacion.Id);
        evaluacion.PostulacionId.Should().Be(asignacion.PostulacionId);
        evaluacion.ConvocatoriaId.Should().Be(asignacion.ConvocatoriaId);
        evaluacion.RubricaEvaluacionId.Should().Be(rubrica.Id);
        evaluacion.EvaluadorId.Should().Be(evaluadorId);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
        evaluacion.FechaInicio.Should().Be(new DateTimeOffset(2026, 11, 25, 18, 0, 0, TimeSpan.Zero));
        evaluacion.FechaEnvio.Should().BeNull();
        evaluacion.PuntajeTotalPonderado.Should().BeNull();
        evaluacion.ComentariosGenerales.Should().Be("Evaluación inicial en curso.");
        evaluacion.MotivoInvalidacion.Should().BeNull();
        evaluacion.Version.Should().Be(1);
        evaluacion.Calificaciones.Should().ContainSingle()
            .Which.Should().Match<Domain.Evaluaciones.Entidades.CalificacionCriterio>(c =>
                c.EvaluacionId == evaluacion.Id
                && c.CriterioEvaluacionId == c1.Id
                && c.PuntajeAsignado == 16.50m
                && c.Comentario == "Buen promedio.");
    }

    // HU 8.1 (RF-08): Comentarios generales nulos, vacíos o de solo espacios se normalizan a nulo.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void CrearBorrador_ConComentariosGeneralesVaciosOEspacios_NormalizaANulo(string? comentarios)
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            comentarios,
            _fechaOperacion,
            evaluadorId);

        // Assert
        evaluacion.ComentariosGenerales.Should().BeNull();
    }

    // HU 8.1 (RF-08): Comentarios generales que exceden 2000 caracteres son rechazados con EVALUACION_INVALIDA (422).
    [Fact]
    public void CrearBorrador_ConComentariosGeneralesExcedidos_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var textoLargo = new string('a', Evaluacion.LongitudMaximaComentariosGenerales + 1);

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            textoLargo,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08): Crear borrador en el instante exacto de la fecha límite está permitido.
    [Fact]
    public void CrearBorrador_EnElInstanteExactoDeFechaLimite_CreaBorrador()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 15.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            evaluadorId);

        // Assert
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
    }

    // HU 8.1 (RF-08 / RN-POS-08): Otro evaluador no puede crear borrador sobre una asignación ajena (403).
    [Fact]
    public void CrearBorrador_ConEvaluadorDistintoAlAsignado_LanzaEvaluacionConfidencial()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, _) = EvaluacionMother.EscenarioConDosCriterios();
        var otroEvaluadorId = UuidV7.Nuevo();

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            otroEvaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionConfidencialException>()
            .Which.Should().Match<EvaluacionConfidencialException>(ex =>
                ex.Codigo == EvaluacionConfidencialException.CodigoError && ex.EstadoHttp == 403);
    }

    // HU 8.1 (RF-08): Crear borrador cuando el instante supera la fecha límite lanza PLAZO_EVALUACION_VENCIDO (409).
    [Fact]
    public void CrearBorrador_CuandoAhoraSuperaFechaLimite_LanzaPlazoEvaluacionVencido()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion.AddSeconds(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<PlazoEvaluacionVencidoException>()
            .Which.Should().Match<PlazoEvaluacionVencidoException>(ex =>
                ex.Codigo == PlazoEvaluacionVencidoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Crear borrador contra una rúbrica en BORRADOR lanza RUBRICA_NO_PUBLICADA (409).
    [Fact]
    public void CrearBorrador_ConRubricaEnBorrador_LanzaRubricaNoPublicada()
    {
        // Arrange
        var (asignacion, rubricaBorrador, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios(
            estadoRubrica: EstadoRubrica.Borrador);

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubricaBorrador,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<RubricaNoPublicadaException>()
            .Which.Should().Match<RubricaNoPublicadaException>(ex =>
                ex.Codigo == RubricaNoPublicadaException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08): Crear borrador con una rúbrica de otra convocatoria lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void CrearBorrador_ConRubricaDeOtraConvocatoria_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, _, _, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var rubricaOtraConvocatoria = RubricaEvaluacionMother.Publicada();
        var criterioAjeno = rubricaOtraConvocatoria.Criterios.First();

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubricaOtraConvocatoria,
            [new DatosCalificacionCriterio(criterioAjeno.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08): Una asignación completada rechaza crear borrador con EVALUACION_YA_ENVIADA (409).
    [Fact]
    public void CrearBorrador_ConAsignacionCompletada_LanzaEvaluacionYaEnviada()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios(
            estadoAsignacion: EstadoAsignacionEvaluacion.Completada);

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionYaEnviadaException>()
            .Which.Should().Match<EvaluacionYaEnviadaException>(ex =>
                ex.Codigo == EvaluacionYaEnviadaException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08): Una asignación reasignada por conflicto rechaza crear borrador con ASIGNACION_NO_EVALUABLE (409).
    [Fact]
    public void CrearBorrador_ConAsignacionReasignadaPorConflicto_LanzaAsignacionNoEvaluable()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios(
            estadoAsignacion: EstadoAsignacionEvaluacion.ReasignadaPorConflicto);

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<AsignacionNoEvaluableException>()
            .Which.Should().Match<AsignacionNoEvaluableException>(ex =>
                ex.Codigo == AsignacionNoEvaluableException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08): Calificaciones vacías, con elemento nulo o con criterio duplicado lanzan EVALUACION_INVALIDA (422).
    [Fact]
    public void CrearBorrador_ConCalificacionesVacias_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, _, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var accion = () => Evaluacion.CrearBorrador(asignacion, rubrica, [], null, _fechaOperacion, evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>();
    }

    // HU 8.1 (RF-08): Un elemento nulo dentro de la colección de calificaciones al crear borrador lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void CrearBorrador_ConElementoNuloEnCalificaciones_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var calificaciones = new DatosCalificacionCriterio[]
        {
            new(c1.Id, 10.00m, null),
            null!
        };

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            calificaciones,
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08): Duplicar un criterio en las calificaciones al crear borrador lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void CrearBorrador_ConCriterioDuplicado_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 10.00m, null),
                new DatosCalificacionCriterio(c1.Id, 12.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>();
    }

    // HU 8.1 (RF-08): Calificar un criterio que no pertenece a la rúbrica lanza CRITERIO_NO_PERTENECE_A_RUBRICA (422).
    [Fact]
    public void CrearBorrador_ConCriterioAjenoARubrica_LanzaCriterioNoPerteneceARubrica()
    {
        // Arrange
        var (asignacion, rubrica, _, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();

        // Act
        var accion = () => Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(UuidV7.Nuevo(), 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Assert
        accion.Should().Throw<CriterioNoPerteneceARubricaException>()
            .Which.Should().Match<CriterioNoPerteneceARubricaException>(ex =>
                ex.Codigo == CriterioNoPerteneceARubricaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08): Actualizar borrador preserva el Id de criterios existentes, agrega nuevos y elimina omitidos.
    [Fact]
    public void ActualizarBorrador_AlSincronizarCriterios_PreservaIdExistenteAgregaNuevosYEliminaOmitidos()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, "Inicial C1")],
            "Comentario 1",
            _fechaOperacion,
            evaluadorId);
        var idOriginalC1 = evaluacion.Calificaciones.Single().Id;

        // Act
        evaluacion.ActualizarBorrador(
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 18.00m, "Actualizado C1"),
                new DatosCalificacionCriterio(c2.Id, 9.00m, "Nuevo C2")
            ],
            "Comentario 2",
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        var idOriginalC2 = evaluacion.Calificaciones.Single(c => c.CriterioEvaluacionId == c2.Id).Id;

        evaluacion.ActualizarBorrador(
            rubrica,
            [new DatosCalificacionCriterio(c2.Id, 10.00m, "Solo C2")],
            null,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(2),
            evaluadorId);

        // Assert
        evaluacion.Version.Should().Be(3);
        evaluacion.ComentariosGenerales.Should().BeNull();
        evaluacion.Calificaciones.Should().ContainSingle()
            .Which.Should().Match<Domain.Evaluaciones.Entidades.CalificacionCriterio>(c =>
                c.Id == idOriginalC2
                && c.CriterioEvaluacionId == c2.Id
                && c.PuntajeAsignado == 10.00m
                && c.Comentario == "Solo C2");
        idOriginalC1.Should().NotBe(idOriginalC2);
    }

    // HU 8.1 (RF-08): Si el 2.º criterio tiene puntaje fuera de rango, ActualizarBorrador falla atómicamente sin mutar el 1.º ni Version.
    [Fact]
    public void ActualizarBorrador_ConPuntajeFueraDeRangoEnSegundoCriterio_NoMutaPrimerCriterioNiVersion()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, "Original C1")],
            "Comentario inicial",
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.ActualizarBorrador(
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 18.00m, "Intento mutación C1"),
                new DatosCalificacionCriterio(c2.Id, 10.01m, "Fuera de rango C2")
            ],
            "Comentario rechazado",
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<PuntajeFueraDeRangoException>();
        evaluacion.Version.Should().Be(1);
        evaluacion.ComentariosGenerales.Should().Be("Comentario inicial");
        evaluacion.Calificaciones.Should().ContainSingle()
            .Which.Should().Match<Domain.Evaluaciones.Entidades.CalificacionCriterio>(c =>
                c.CriterioEvaluacionId == c1.Id
                && c.PuntajeAsignado == 10.00m
                && c.Comentario == "Original C1"
                && c.Version == 1);
    }

    // HU 8.1 (RF-08 / RN-POS-08): Actualizar borrador con evaluador ajeno lanza EVALUACION_CONFIDENCIAL (403).
    [Fact]
    public void ActualizarBorrador_ConEvaluadorAjeno_LanzaEvaluacionConfidencial()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.ActualizarBorrador(
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 12.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<EvaluacionConfidencialException>()
            .Which.EstadoHttp.Should().Be(403);
    }

    // HU 8.1 (RF-08): Actualizar borrador fuera del plazo límite lanza PLAZO_EVALUACION_VENCIDO (409).
    [Fact]
    public void ActualizarBorrador_CuandoPlazoEstaVencido_LanzaPlazoEvaluacionVencido()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.ActualizarBorrador(
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 12.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            asignacion.FechaLimiteEvaluacion.AddSeconds(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<PlazoEvaluacionVencidoException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Actualizar borrador con rúbrica en BORRADOR lanza RUBRICA_NO_PUBLICADA (409).
    [Fact]
    public void ActualizarBorrador_ConRubricaEnBorrador_LanzaRubricaNoPublicada()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);
        var rubricaBorrador = RubricaEvaluacionMother.EnBorrador();

        // Act
        var accion = () => evaluacion.ActualizarBorrador(
            rubricaBorrador,
            [new DatosCalificacionCriterio(c1.Id, 12.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<RubricaNoPublicadaException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    // HU 8.1 (RF-08): Actualizar borrador con una rúbrica publicada diferente a RubricaEvaluacionId lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void ActualizarBorrador_ConRubricaDeOtroId_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);
        var otraRubricaPublicada = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => evaluacion.ActualizarBorrador(
            otraRubricaPublicada,
            [new DatosCalificacionCriterio(otraRubricaPublicada.Criterios.First().Id, 12.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.EstadoHttp.Should().Be(422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Enviar definitiva con todos los criterios calcula puntaje ponderado (77.00) y fija estado/fecha UTC.
    [Fact]
    public void EnviarDefinitiva_ConTodosLosCriteriosCalificados_CalculaPuntaje77YTransicionaAEnviadaDefinitiva()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 15.00m, "C1"),
                new DatosCalificacionCriterio(c2.Id, 8.00m, "C2")
            ],
            "Conclusión final",
            _fechaOperacion,
            evaluadorId);
        var fechaEnvioCaracas = new DateTimeOffset(2026, 11, 28, 16, 45, 0, TimeSpan.FromHours(-4));

        // Act
        evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            fechaEnvioCaracas,
            evaluadorId);

        // Assert
        evaluacion.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
        evaluacion.PuntajeTotalPonderado.Should().Be(77.00m);
        evaluacion.FechaEnvio.Should().Be(new DateTimeOffset(2026, 11, 28, 20, 45, 0, TimeSpan.Zero));
        evaluacion.FechaUltimaModificacion.Should().Be(new DateTimeOffset(2026, 11, 28, 20, 45, 0, TimeSpan.Zero));
        evaluacion.Version.Should().Be(2);
    }

    // HU 8.1 (RF-08): Enviar definitiva con criterios faltantes lanza EVALUACION_INCOMPLETA (422) sin mutar estado.
    [Fact]
    public void EnviarDefinitiva_ConCriteriosFaltantes_LanzaEvaluacionIncompletaYSinMutar()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 15.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionIncompletaException>()
            .Which.Should().Match<EvaluacionIncompletaException>(ex =>
                ex.Codigo == EvaluacionIncompletaException.CodigoError && ex.EstadoHttp == 422);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
        evaluacion.FechaEnvio.Should().BeNull();
        evaluacion.PuntajeTotalPonderado.Should().BeNull();
        evaluacion.Version.Should().Be(1);
    }

    // HU 8.1 (RF-08 / RN-POS-08): Enviar definitiva con evaluador ajeno lanza EVALUACION_CONFIDENCIAL (403).
    [Fact]
    public void EnviarDefinitiva_ConEvaluadorAjeno_LanzaEvaluacionConfidencial()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 15.00m, null),
                new DatosCalificacionCriterio(c2.Id, 8.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<EvaluacionConfidencialException>()
            .Which.EstadoHttp.Should().Be(403);
    }

    // HU 8.1 (RF-08): Enviar definitiva después de la fecha límite lanza PLAZO_EVALUACION_VENCIDO (409).
    [Fact]
    public void EnviarDefinitiva_CuandoPlazoEstaVencido_LanzaPlazoEvaluacionVencido()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 15.00m, null),
                new DatosCalificacionCriterio(c2.Id, 8.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            asignacion.FechaLimiteEvaluacion.AddSeconds(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<PlazoEvaluacionVencidoException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Enviar definitiva con rúbrica en BORRADOR lanza RUBRICA_NO_PUBLICADA (409).
    [Fact]
    public void EnviarDefinitiva_ConRubricaEnBorrador_LanzaRubricaNoPublicada()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 15.00m, null),
                new DatosCalificacionCriterio(c2.Id, 8.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);
        var rubricaBorrador = RubricaEvaluacionMother.EnBorrador();

        // Act
        var accion = () => evaluacion.EnviarDefinitiva(
            rubricaBorrador,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<RubricaNoPublicadaException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    // HU 8.1 (RF-08): Enviar definitiva con una rúbrica publicada distinta a RubricaEvaluacionId lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void EnviarDefinitiva_ConRubricaDeOtroId_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 15.00m, null),
                new DatosCalificacionCriterio(c2.Id, 8.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);
        var otraRubricaPublicada = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => evaluacion.EnviarDefinitiva(
            otraRubricaPublicada,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(1),
            evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.EstadoHttp.Should().Be(422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Una evaluación ya enviada definitiva es inmutable ante actualizaciones o reenvíos (409).
    [Fact]
    public void ActualizarBorrador_YEnviarDefinitiva_CuandoYaFueEnviada_LanzaEvaluacionYaEnviada()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 20.00m, null),
                new DatosCalificacionCriterio(c2.Id, 10.00m, null)
            ],
            "Final",
            _fechaOperacion,
            evaluadorId);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, _fechaOperacion.AddHours(1), evaluadorId);

        // Act
        var actualizar = () => evaluacion.ActualizarBorrador(
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 5.00m, null)],
            "Intento",
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(2),
            evaluadorId);
        var reenviar = () => evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(2),
            evaluadorId);

        // Assert
        actualizar.Should().Throw<EvaluacionYaEnviadaException>().Which.EstadoHttp.Should().Be(409);
        reenviar.Should().Throw<EvaluacionYaEnviadaException>().Which.EstadoHttp.Should().Be(409);
        evaluacion.PuntajeTotalPonderado.Should().Be(100.00m);
        evaluacion.Version.Should().Be(2);
    }

    // HU 8.1 (RF-08 / RN-POS-06): Invalidar por conflicto normaliza el motivo, actualiza estado e impide ediciones o reenvíos.
    [Fact]
    public void InvalidarPorConflicto_ConMotivoValido_TransicionaAInvalidadaEImpideOperacionesPosteriores()
    {
        // Arrange
        var (asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(c1.Id, 10.00m, null),
                new DatosCalificacionCriterio(c2.Id, 5.00m, null)
            ],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        evaluacion.InvalidarPorConflicto(
            "  Vínculo familiar declarado con el postulante.  ",
            _fechaOperacion.AddHours(1),
            evaluadorId);

        var actualizar = () => evaluacion.ActualizarBorrador(
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 12.00m, null)],
            null,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(2),
            evaluadorId);
        var enviar = () => evaluacion.EnviarDefinitiva(
            rubrica,
            asignacion.FechaLimiteEvaluacion,
            _fechaOperacion.AddHours(2),
            evaluadorId);
        var reinvalidar = () => evaluacion.InvalidarPorConflicto(
            "Segundo intento",
            _fechaOperacion.AddHours(2),
            evaluadorId);

        // Assert
        evaluacion.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        evaluacion.MotivoInvalidacion.Should().Be("Vínculo familiar declarado con el postulante.");
        evaluacion.Version.Should().Be(2);
        actualizar.Should().Throw<EvaluacionInvalidadaException>().Which.EstadoHttp.Should().Be(409);
        enviar.Should().Throw<EvaluacionInvalidadaException>().Which.EstadoHttp.Should().Be(409);
        reinvalidar.Should().Throw<EvaluacionInvalidadaException>().Which.EstadoHttp.Should().Be(409);
    }

    // HU 8.1 (RF-08 / RN-POS-06): Invalidar por conflicto con motivo vacío o de solo espacios lanza EVALUACION_INVALIDA (422).
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void InvalidarPorConflicto_ConMotivoVacioOEspacios_LanzaEvaluacionInvalida(string motivoInvalido)
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);

        // Act
        var accion = () => evaluacion.InvalidarPorConflicto(motivoInvalido, _fechaOperacion.AddHours(1), evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
    }

    // HU 8.1 (RF-08 / RN-POS-06): Invalidar por conflicto con motivo superior a 1000 caracteres lanza EVALUACION_INVALIDA (422).
    [Fact]
    public void InvalidarPorConflicto_ConMotivoQueExcede1000Caracteres_LanzaEvaluacionInvalida()
    {
        // Arrange
        var (asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioConDosCriterios();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, null)],
            null,
            _fechaOperacion,
            evaluadorId);
        var motivoExcedido = new string('m', Evaluacion.LongitudMaximaMotivoInvalidacion + 1);

        // Act
        var accion = () => evaluacion.InvalidarPorConflicto(motivoExcedido, _fechaOperacion.AddHours(1), evaluadorId);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
    }
}
