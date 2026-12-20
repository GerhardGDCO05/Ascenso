using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ListarResultadosConsolidadosConvocatoria;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Caso de uso ListarResultadosConsolidadosConvocatoriaQueryHandler — listado paginado con filtros y validación de rangos.
public sealed class ListarResultadosConsolidadosConvocatoriaQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static ListarResultadosConsolidadosConvocatoriaQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            new ListarResultadosConsolidadosConvocatoriaQueryValidator());

    // HU 9.1 (RF-09): Consulta paginada con filtros proyecta página y metadatos de resultados consolidados.
    [Fact]
    public async Task ListarResultadosConsolidados_ConFiltrosValidos_RetornaPaginaProyectada()
    {
        // Arrange (Stub repositorio)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, puntajeConsolidado: 90.00m, diferencia: 25.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, puntajeConsolidado: 82.00m, diferencia: 22.00m, fechaConsolidacion: _fechaBase.AddMinutes(5));

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ListarPorConvocatoriaAsync(convocatoriaId, true, false, 1, 20, cts.Token)
            .Returns(new PaginaResultado<ResultadoConsolidadoRanking>([r1, r2], 2));

        var sut = CrearSut(resultadoRepo: resultadoRepo);
        var query = new ListarResultadosConsolidadosConvocatoriaQuery(
            convocatoriaId,
            AlertaDiscrepancia: true,
            DiscrepanciaRevisada: false,
            Pagina: 1,
            Tamano: 20);

        // Act
        var pagina = await sut.HandleAsync(query, cts.Token);

        // Assert
        pagina.Pagina.Should().Be(1);
        pagina.Tamano.Should().Be(20);
        pagina.Total.Should().Be(2);
        pagina.Items.Select(i => i.PostulacionId).Should().Equal(r1.PostulacionId, r2.PostulacionId);
        pagina.Items.Should().OnlyContain(i => i.EstadoConfirmacionRanking == "PROVISIONAL");
    }

    // HU 9.1 (RF-09): ConvocatoriaId vacío falla validación con VALIDACION_FALLIDA sin invocar el repositorio.
    [Fact]
    public async Task ListarResultadosConsolidados_ConConvocatoriaIdVacio_LanzaValidacionFallida()
    {
        // Arrange (Dummy repositorio)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var sut = CrearSut(resultadoRepo: resultadoRepo);

        // Act
        var accion = () => sut.HandleAsync(new ListarResultadosConsolidadosConvocatoriaQuery(Guid.Empty));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.1 (RF-09): Parámetros de paginación fuera de rango fallan validación con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task ListarResultadosConsolidados_ConPaginacionFueraDeRango_LanzaValidacionFallida(
        int pagina,
        int tamano)
    {
        // Arrange (Dummy repositorio)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var sut = CrearSut(resultadoRepo: resultadoRepo);

        // Act
        var accion = () => sut.HandleAsync(
            new ListarResultadosConsolidadosConvocatoriaQuery(UuidV7.Nuevo(), Pagina: pagina, Tamano: tamano));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
    }
}
