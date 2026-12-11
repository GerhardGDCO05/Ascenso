using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerResultadoConsolidadoPostulacion;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Caso de uso ObtenerResultadoConsolidadoPostulacionQueryHandler — detalle con notas ordenadas y exclusión de no definitivas.
public sealed class ObtenerResultadoConsolidadoPostulacionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        ResultadoConsolidadoMother.FechaBase;

    private static ObtenerResultadoConsolidadoPostulacionQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IConsultaDatosConsolidacionRepository? consultaDatosRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            consultaDatosRepo ?? Substitute.For<IConsultaDatosConsolidacionRepository>(),
            new ObtenerResultadoConsolidadoPostulacionQueryValidator());

    // HU 9.1 (RF-09): Retorna detalle del resultado consolidado con notas definitivas ordenadas cronológicamente y excluyendo borradores/invalidadas.
    [Fact]
    public async Task ObtenerResultadoConsolidado_CuandoExisteResultado_RetornaDetalleConNotasDefinitivasOrdenadas()
    {
        // Arrange (Stubs de lectura)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, postulacionId, puntajeConsolidado: 85.50m, diferencia: 21.00m);

        var (_, evalTardia) = ResultadoConsolidadoMother.EvaluacionCompleta(
            convocatoriaId, postulacionId, 96.00m, fechaEnvio: _fechaBase.AddDays(5));
        var (_, evalTemprana) = ResultadoConsolidadoMother.EvaluacionCompleta(
            convocatoriaId, postulacionId, 75.00m, fechaEnvio: _fechaBase.AddDays(4));
        var borrador = ResultadoConsolidadoMother.EvaluacionBorrador(convocatoriaId, postulacionId, 40.00m);
        var invalidada = ResultadoConsolidadoMother.EvaluacionInvalidada(
            convocatoriaId, postulacionId, 30.00m, fechaEnvio: _fechaBase.AddDays(3));

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, cts.Token).Returns(agregado);

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, cts.Token)
            .Returns([evalTardia, borrador, invalidada, evalTemprana]);

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo);

        // Act
        var detalle = await sut.HandleAsync(
            new ObtenerResultadoConsolidadoPostulacionQuery(postulacionId),
            cts.Token);

        // Assert
        detalle.Id.Should().Be(agregado.Id);
        detalle.PostulacionId.Should().Be(postulacionId);
        detalle.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        detalle.PuntajeConsolidado.Should().Be(85.50m);
        detalle.Evaluaciones.Select(e => e.EvaluacionId).Should().Equal(evalTemprana.Id, evalTardia.Id);
    }

    // HU 9.1 (RF-09): Si no existe resultado consolidado lanza ResultadoConsolidadoNoEncontradoException (404) sin consultar evaluaciones.
    [Fact]
    public async Task ObtenerResultadoConsolidado_CuandoNoExisteResultado_LanzaNoEncontrado()
    {
        // Arrange (Stub devuelve null + Dummy datosRepo)
        var postulacionId = UuidV7.Nuevo();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerResultadoConsolidadoPostulacionQuery(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<ResultadoConsolidadoNoEncontradoException>()
            .Where(ex => ex.Codigo == "RESULTADO_CONSOLIDADO_NO_ENCONTRADO" && ex.EstadoHttp == 404);
        datosRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.1 (RF-09): PostulacionId vacío falla validación con código VALIDACION_FALLIDA sin invocar repositorios.
    [Fact]
    public async Task ObtenerResultadoConsolidado_ConPostulacionIdVacio_LanzaValidacionFallida()
    {
        // Arrange (Dummies)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerResultadoConsolidadoPostulacionQuery(Guid.Empty));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        datosRepo.ReceivedCalls().Should().BeEmpty();
    }
}
