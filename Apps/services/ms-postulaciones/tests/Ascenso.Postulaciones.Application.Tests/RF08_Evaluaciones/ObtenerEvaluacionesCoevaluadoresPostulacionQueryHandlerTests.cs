using Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerEvaluacionesCoevaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.2 / RN-POS-08): Caso de uso ObtenerEvaluacionesCoevaluadoresPostulacionQueryHandler — visibilidad post-cierre y anonimización.
public sealed class ObtenerEvaluacionesCoevaluadoresPostulacionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 15, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _inicioVentana =
        EvaluacionMother.InicioVentanaPorDefecto;

    private static readonly DateTimeOffset _cierreVentana =
        EvaluacionMother.CierreVentanaPorDefecto;

    private static readonly DateTimeOffset _ahoraPostCierre =
        _cierreVentana.AddSeconds(1);

    private static ObtenerEvaluacionesCoevaluadoresPostulacionQueryHandler CrearSut(
        IUsuarioActual? usuario = null,
        IConsultaEvaluacionesCoevaluadoresRepository? coevaluadoresRepo = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        DateTimeOffset? ahora = null)
        => new(
            usuario ?? EvaluacionMother.UsuarioAutenticado(),
            coevaluadoresRepo ?? Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>(),
            convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            new ObtenerEvaluacionesCoevaluadoresPostulacionQueryValidator(),
            new FakeTimeProvider(ahora ?? _ahoraPostCierre));

    private static (
        Guid ConvocatoriaId,
        Guid PostulacionId,
        Guid EvaluadorAId,
        AsignacionEvaluacion AsignacionA,
        Evaluacion PropiaDefinitiva,
        Evaluacion DefinitivaB,
        Evaluacion BorradorC,
        Evaluacion InvalidadaD) CrearEscenarioCoevaluadores()
    {
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evalA = UuidV7.Nuevo();
        var evalB = UuidV7.Nuevo();
        var evalC = UuidV7.Nuevo();
        var evalD = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(programaId, convocatoriaId, "Comité Excelencia", UuidV7.Nuevo(), _fechaBase, coordinadorId);
        var mA = comite.AgregarMiembro(evalA, TipoEvaluador.Externo, _fechaBase.AddDays(1), coordinadorId);
        var mB = comite.AgregarMiembro(evalB, TipoEvaluador.Interno, _fechaBase.AddDays(1), coordinadorId);
        var mC = comite.AgregarMiembro(evalC, TipoEvaluador.Externo, _fechaBase.AddDays(1), coordinadorId);
        var mD = comite.AgregarMiembro(evalD, TipoEvaluador.Interno, _fechaBase.AddDays(1), coordinadorId);

        var aA = AsignacionEvaluacion.Crear(comite, mA.Id, postulacionId, _fechaBase.AddDays(2), _cierreVentana, coordinadorId);
        var aB = AsignacionEvaluacion.Crear(comite, mB.Id, postulacionId, _fechaBase.AddDays(2), _cierreVentana, coordinadorId);
        var aC = AsignacionEvaluacion.Crear(comite, mC.Id, postulacionId, _fechaBase.AddDays(2), _cierreVentana, coordinadorId);
        var aD = AsignacionEvaluacion.Crear(comite, mD.Id, postulacionId, _fechaBase.AddDays(2), _cierreVentana, coordinadorId);

        var rubrica = RubricaEvaluacion.Crear(programaId, convocatoriaId, "Rúbrica", _fechaBase, coordinadorId);
        var c1 = rubrica.AgregarCriterio("C1", "Desc", 100.00m, 0.00m, 20.00m, _fechaBase.AddMinutes(1), coordinadorId);
        rubrica.Publicar(_fechaBase.AddMinutes(2), coordinadorId);

        var propia = Evaluacion.CrearBorrador(aA, rubrica, [new DatosCalificacionCriterio(c1.Id, 18.00m, "A")], "Evaluación de A", _inicioVentana.AddDays(1), evalA);
        propia.EnviarDefinitiva(rubrica, aA.FechaLimiteEvaluacion, _inicioVentana.AddDays(2), evalA);

        var definitivaB = Evaluacion.CrearBorrador(aB, rubrica, [new DatosCalificacionCriterio(c1.Id, 16.00m, "B")], "Evaluación de B", _inicioVentana.AddDays(1), evalB);
        definitivaB.EnviarDefinitiva(rubrica, aB.FechaLimiteEvaluacion, _inicioVentana.AddDays(2), evalB);

        var borradorC = Evaluacion.CrearBorrador(aC, rubrica, [new DatosCalificacionCriterio(c1.Id, 14.00m, "C")], "Borrador de C", _inicioVentana.AddDays(1), evalC);

        var invalidadaD = Evaluacion.CrearBorrador(aD, rubrica, [new DatosCalificacionCriterio(c1.Id, 15.00m, "D")], "Invalidada de D", _inicioVentana.AddDays(1), evalD);
        invalidadaD.EnviarDefinitiva(rubrica, aD.FechaLimiteEvaluacion, _inicioVentana.AddDays(2), evalD);
        invalidadaD.InvalidarPorConflicto("Conflicto sobrevenido", _inicioVentana.AddDays(3), evalD);

        return (convocatoriaId, postulacionId, evalA, aA, propia, definitivaB, borradorC, invalidadaD);
    }

    // HU 8.2 (RF-08 / RN-POS-08): Tras el cierre retorna solo evaluaciones definitivas de otros evaluadores (excluye propia, borradores e invalidadas).
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada)]
    public async Task ObtenerCoevaluadores_CuandoPeriodoCerro_RetornaSoloDefinitivasDePares(
        EstadoConvocatoriaExterna estadoConvocatoria)
    {
        // Arrange (Stubs de coevaluadores y ventana cerrada)
        var (convocatoriaId, postulacionId, evalA, asignacionA, propia, definitivaB, borradorC, invalidadaD) =
            CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        repo.ListarDefinitivasDeCoevaluadoresAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns([propia, definitivaB, borradorC, invalidadaD]);

        var cliente = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(convocatoriaId, estadoConvocatoria));

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.FechaCierreRevision.Should().Be(_cierreVentana);
        resultado.Evaluaciones.Should().ContainSingle();
        resultado.Evaluaciones[0].EvaluacionId.Should().Be(definitivaB.Id);
        resultado.Evaluaciones[0].Estado.Should().Be("ENVIADA_DEFINITIVA");
        resultado.Evaluaciones[0].PuntajeTotalPonderado.Should().Be(80.00m);
        resultado.Evaluaciones[0].ComentariosGenerales.Should().Be("Evaluación de B");
    }

    // HU 8.2 (RF-08 / RN-POS-08): Si no existen evaluaciones definitivas de pares tras el cierre retorna lista vacía con fecha de cierre.
    [Fact]
    public async Task ObtenerCoevaluadores_SinDefinitivasDeParesTrasCierre_RetornaListaVacia()
    {
        // Arrange (Stubs sin evaluaciones de pares)
        var (convocatoriaId, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        repo.ListarDefinitivasDeCoevaluadoresAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns([]);

        var cliente = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(convocatoriaId, EstadoConvocatoriaExterna.Cerrada));

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.Evaluaciones.Should().BeEmpty();
        resultado.FechaCierreRevision.Should().Be(_cierreVentana);
    }

    // HU 8.2 (RF-08 / RN-POS-08): Sin asignación vigente o con asignación reasignada por conflicto rechaza con 403 sin invocar MS-PRG.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObtenerCoevaluadores_SinAsignacionVigenteOReasignada_LanzaConfidencialSinInvocarMsPrg(
        bool asignacionNula)
    {
        // Arrange (Stub de asignación nula o reasignada + Dummy de cliente MS-PRG)
        var (_, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        if (!asignacionNula)
        {
            asignacionA.ReasignarPorConflicto(_inicioVentana.AddDays(1), evalA);
        }

        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionNula ? null : asignacionA);
        var clienteDummy = Substitute.For<IConvocatoriaEvaluacionClient>();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: clienteDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionConfidencialException>()
            .Where(ex => ex.Codigo == EvaluacionConfidencialException.CodigoError && ex.EstadoHttp == 403);
        clienteDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 8.2 (RF-08 / RN-POS-08): Mientras el periodo de revisión no ha cerrado (o convocatoria en borrador), lanza PERIODO_REVISION_ABIERTO (409).
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 3)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, -1)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 1)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 2)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 2)]
    public async Task ObtenerCoevaluadores_CuandoPeriodoNoHaCerrado_LanzaPeriodoRevisionAbierto(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int puntoTemporal)
    {
        // Arrange (Stubs con ventana abierta o borrador)
        var (convocatoriaId, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var cliente = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(convocatoriaId, estadoConvocatoria));
        var ahora = puntoTemporal switch
        {
            -1 => _inicioVentana.AddTicks(-1),
            1 => _inicioVentana.AddDays(3),
            2 => _cierreVentana,
            3 => _cierreVentana.AddDays(1),
            _ => throw new ArgumentOutOfRangeException(nameof(puntoTemporal))
        };

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente,
            ahora: ahora);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionAbiertoException>()
            .Where(ex => ex.Codigo == PeriodoRevisionAbiertoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.2 (RF-08): Convocatoria cancelada (409), no encontrada en MS-PRG (404) o indisponible (503) propagan la excepción correspondiente.
    [Fact]
    public async Task ObtenerCoevaluadores_CuandoConvocatoriaEstaCancelada_Lanza409()
    {
        // Arrange (Stub con convocatoria cancelada)
        var (convocatoriaId, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var cliente = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(convocatoriaId, EstadoConvocatoriaExterna.Cancelada));

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaCanceladaException>()
            .Where(ex => ex.EstadoHttp == 409);
    }

    // HU 8.2 (RF-08): Si MS-PRG no encuentra la convocatoria lanza CONVOCATORIA_NO_ENCONTRADA (404).
    [Fact]
    public async Task ObtenerCoevaluadores_CuandoConvocatoriaNoExisteEnMsPrg_Lanza404()
    {
        // Arrange (Stub de MS-PRG retornando nulo)
        var (_, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var cliente = EvaluacionMother.ClienteConvocatoriaConVentana(null);

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
    }

    // HU 8.2 (RF-08 / DEC-08): Si MS-PRG no responde falla cerrado con 503 DependenciaNoDisponibleException.
    [Fact]
    public async Task ObtenerCoevaluadores_CuandoMsPrgNoResponde_FallaCerradoCon503()
    {
        // Arrange (Stub fail-closed en MS-PRG)
        var (convocatoriaId, postulacionId, evalA, asignacionA, _, _, _, _) = CrearEscenarioCoevaluadores();
        var repo = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repo.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evalA, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns<Task<VentanaRevisionConvocatoria?>>(_ => throw new DependenciaNoDisponibleException());

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evalA),
            coevaluadoresRepo: repo,
            convocatoriaClient: cliente);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
    }

    // HU 8.2 (RF-08): PostulacionId vacío falla con EVALUACION_INVALIDA sin invocar repositorios ni MS-PRG.
    [Fact]
    public async Task ObtenerCoevaluadores_ConPostulacionIdVacio_LanzaEvaluacionInvalida()
    {
        // Arrange (Dummies de repositorio y cliente MS-PRG)
        var repoDummy = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        var clienteDummy = Substitute.For<IConvocatoriaEvaluacionClient>();
        var sut = CrearSut(coevaluadoresRepo: repoDummy, convocatoriaClient: clienteDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(Guid.Empty),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().ContainSingle(e => e.ErrorCode == "EVALUACION_INVALIDA");
        repoDummy.ReceivedCalls().Should().BeEmpty();
        clienteDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 8.2 (RF-08): Usuario no autenticado rechaza con NO_AUTENTICADO (401) sin consultar repositorios.
    [Fact]
    public async Task ObtenerCoevaluadores_SinUsuarioAutenticado_Lanza401()
    {
        // Arrange (Stub de usuario no autenticado + Dummy de repositorio)
        var repoDummy = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioNoAutenticado(),
            coevaluadoresRepo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesCoevaluadoresPostulacionQuery(UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>()
            .Where(ex => ex.EstadoHttp == 401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }
}
