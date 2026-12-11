using Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerMiEvaluacionPorAsignacion;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Caso de uso ObtenerMiEvaluacionPorAsignacionQueryHandler — lectura propia y confidencialidad.
public sealed class ObtenerMiEvaluacionPorAsignacionQueryHandlerTests
{
    private static ObtenerMiEvaluacionPorAsignacionQueryHandler CrearSut(
        IUsuarioActual? usuario = null,
        IConsultaAsignacionParaEvaluacionRepository? asignacionRepo = null,
        IEvaluacionRepository? evaluacionRepo = null)
        => new(
            usuario ?? EvaluacionMother.UsuarioAutenticado(),
            asignacionRepo ?? Substitute.For<IConsultaAsignacionParaEvaluacionRepository>(),
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            new ObtenerMiEvaluacionPorAsignacionQueryValidator());

    // HU 8.1 (RF-08): Retorna la evaluación propia proyectada a DTO cuando la asignación pertenece al evaluador autenticado.
    [Fact]
    public async Task ObtenerMiEvaluacion_CuandoExisteYEsPropia_RetornaEvaluacionDto()
    {
        // Arrange (Stubs de lectura de asignación y evaluación)
        var (_, asignacion, _, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador(completo: false);
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            evaluacionRepo: evaluacionRepo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerMiEvaluacionPorAsignacionQuery(asignacion.Id),
            CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(evaluacion.Id);
        resultado.AsignacionEvaluacionId.Should().Be(asignacion.Id);
        resultado.Estado.Should().Be("BORRADOR");
        resultado.Calificaciones.Should().ContainSingle();
    }

    // HU 8.1 (RF-08 / RN-POS-08): Si la asignación pertenece a otro evaluador lanza EVALUACION_CONFIDENCIAL (403) sin consultar la evaluación.
    [Fact]
    public async Task ObtenerMiEvaluacion_CuandoAsignacionEsDeOtroEvaluador_LanzaConfidencialSinConsultarEvaluacion()
    {
        // Arrange (Stub de asignación + Dummy de repositorio de evaluaciones)
        var (_, asignacion, _, _, _) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var evaluacionDummy = Substitute.For<IEvaluacionRepository>();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(UuidV7.Nuevo()),
            asignacionRepo: asignacionRepo,
            evaluacionRepo: evaluacionDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMiEvaluacionPorAsignacionQuery(asignacion.Id),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionConfidencialException>()
            .Where(ex => ex.Codigo == EvaluacionConfidencialException.CodigoError && ex.EstadoHttp == 403);
        evaluacionDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 8.1 (RF-08): Si la asignación no existe lanza ASIGNACION_NO_ENCONTRADA (404).
    [Fact]
    public async Task ObtenerMiEvaluacion_CuandoAsignacionNoExiste_Lanza404()
    {
        // Arrange (Stub vacío de asignación)
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AsignacionEvaluacion?)null);
        var sut = CrearSut(asignacionRepo: asignacionRepo);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMiEvaluacionPorAsignacionQuery(UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<AsignacionEvaluacionNoEncontradaException>()
            .Where(ex => ex.Codigo == AsignacionEvaluacionNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
    }

    // HU 8.1 (RF-08): Si la asignación existe pero aún no tiene borrador lanza EVALUACION_NO_ENCONTRADA (404).
    [Fact]
    public async Task ObtenerMiEvaluacion_CuandoEvaluacionNoExiste_Lanza404()
    {
        // Arrange (Stub de asignación + Stub vacío de evaluación)
        var (_, asignacion, _, _, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns((Evaluacion?)null);

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            evaluacionRepo: evaluacionRepo);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMiEvaluacionPorAsignacionQuery(asignacion.Id),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionNoEncontradaException>()
            .Where(ex => ex.Codigo == EvaluacionNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
    }

    // HU 8.1 (RF-08): Un identificador de asignación vacío falla con VALIDACION_FALLIDA sin invocar repositorios.
    [Fact]
    public async Task ObtenerMiEvaluacion_ConAsignacionIdVacio_LanzaValidacionFallida()
    {
        // Arrange (Dummy de repositorio de asignaciones)
        var asignacionDummy = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        var sut = CrearSut(asignacionRepo: asignacionDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMiEvaluacionPorAsignacionQuery(Guid.Empty),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().ContainSingle(e => e.ErrorCode == "VALIDACION_FALLIDA");
        asignacionDummy.ReceivedCalls().Should().BeEmpty();
    }
}
