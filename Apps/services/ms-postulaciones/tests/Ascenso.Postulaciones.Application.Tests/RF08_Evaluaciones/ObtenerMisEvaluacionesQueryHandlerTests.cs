using Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerMisEvaluaciones;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Caso de uso ObtenerMisEvaluacionesQueryHandler — listado paginado, filtro por ?estado= y validación VALIDACION_FALLIDA.
public sealed class ObtenerMisEvaluacionesQueryHandlerTests
{
    private static ObtenerMisEvaluacionesQueryHandler CrearSut(
        IUsuarioActual? usuario = null,
        IEvaluacionRepository? evaluacionRepo = null)
        => new(
            usuario ?? EvaluacionMother.UsuarioAutenticado(),
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            new ObtenerMisEvaluacionesQueryValidator());

    // HU 8.1 (RF-08): Lista las evaluaciones del evaluador autenticado traduciendo el código ?estado=BORRADOR y paginación.
    [Fact]
    public async Task ObtenerMisEvaluaciones_ConEstadoValidoYPaginacion_RetornaResumenPaginado()
    {
        // Arrange (Stub de listado por evaluador)
        var (_, _, _, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador(completo: false);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo
            .ListarPorEvaluadorAsync(evaluadorId, EstadoEvaluacion.Borrador, 2, 15, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<Evaluacion>([evaluacion], 22));

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            evaluacionRepo: evaluacionRepo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerMisEvaluacionesQuery("BORRADOR", 2, 15),
            CancellationToken.None);

        // Assert
        resultado.Pagina.Should().Be(2);
        resultado.Tamano.Should().Be(15);
        resultado.Total.Should().Be(22);
        resultado.Items.Should().ContainSingle();
        resultado.Items[0].EvaluacionId.Should().Be(evaluacion.Id);
        resultado.Items[0].Estado.Should().Be("BORRADOR");
        resultado.Items[0].CantidadCriteriosCalificados.Should().Be(1);
    }

    // HU 8.1 (RF-08): Sin filtro de estado consulta todas las evaluaciones del evaluador autenticado.
    [Fact]
    public async Task ObtenerMisEvaluaciones_SinFiltroEstado_RetornaTodasLasEvaluacionesDelEvaluador()
    {
        // Arrange (Stub de listado sin filtro de estado)
        var (_, _, _, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo
            .ListarPorEvaluadorAsync(evaluadorId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<Evaluacion>([evaluacion], 1));

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            evaluacionRepo: evaluacionRepo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerMisEvaluacionesQuery(), CancellationToken.None);

        // Assert
        resultado.Total.Should().Be(1);
        resultado.Items.Should().ContainSingle();
    }

    // HU 8.1 (RF-08): Paginación fuera de rango rechaza con VALIDACION_FALLIDA sin consultar el repositorio.
    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task ObtenerMisEvaluaciones_ConPaginacionFueraDeRango_LanzaValidacionFallida(int pagina, int tamano)
    {
        // Arrange (Dummy de repositorio de evaluaciones)
        var evaluacionDummy = Substitute.For<IEvaluacionRepository>();
        var sut = CrearSut(evaluacionRepo: evaluacionDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMisEvaluacionesQuery(null, pagina, tamano),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        evaluacionDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 8.1 (RF-08): Un parámetro ?estado= inválido falla en FluentValidation con VALIDACION_FALLIDA sin consultar el repositorio.
    [Theory]
    [InlineData("INVALIDO")]
    [InlineData("APROBADA")]
    public async Task ObtenerMisEvaluaciones_ConEstadoInvalido_LanzaValidacionFallida(string estadoInvalido)
    {
        // Arrange (Dummy de repositorio de evaluaciones)
        var evaluacionDummy = Substitute.For<IEvaluacionRepository>();
        var sut = CrearSut(evaluacionRepo: evaluacionDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMisEvaluacionesQuery(estadoInvalido, 1, 20),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ObtenerMisEvaluacionesQuery.Estado)
            && e.ErrorCode == "VALIDACION_FALLIDA");
        evaluacionDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 8.1 (RF-08): Usuario no autenticado rechaza con NO_AUTENTICADO (401) sin consultar el repositorio.
    [Fact]
    public async Task ObtenerMisEvaluaciones_SinUsuarioAutenticado_Lanza401()
    {
        // Arrange (Stub de usuario no autenticado + Dummy de repositorio)
        var evaluacionDummy = Substitute.For<IEvaluacionRepository>();
        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioNoAutenticado(),
            evaluacionRepo: evaluacionDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerMisEvaluacionesQuery(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>()
            .Where(ex => ex.Codigo == NoAutenticadoException.CodigoError && ex.EstadoHttp == 401);
        evaluacionDummy.ReceivedCalls().Should().BeEmpty();
    }
}
