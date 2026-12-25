using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1): Validación de filtros de consulta y agregación determinista del resumen global.
public sealed class ObtenerIndicadoresDireccionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = IndicadoresDireccionApplicationMother.FechaFija;

    private static ObtenerIndicadoresDireccionQueryHandler CrearSut(IIndicadoresDireccionLectura? lectura = null)
        => new(lectura ?? Substitute.For<IIndicadoresDireccionLectura>());

    // HU 40.1 (RF-40): Normaliza el filtro de moneda ISO 4217 a mayúsculas y delega al puerto de solo lectura.
    [Fact]
    public async Task ObtenerIndicadores_ConMonedaValidaEnMinusculas_NormalizaYRetornaPanel()
    {
        // Arrange (Stub del puerto de lectura)
        var periodoId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var esperado = PanelIndicadoresDireccionDto.Construir(
            [],
            new FiltrosIndicadoresDireccionDto(periodoId, programaId, "USD"));
        var lectura = Substitute.For<IIndicadoresDireccionLectura>();
        lectura.ObtenerPanelAsync(new FiltroIndicadoresDireccion(periodoId, programaId, "USD"), Arg.Any<CancellationToken>())
            .Returns(esperado);
        var sut = CrearSut(lectura);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerIndicadoresDireccionQuery(periodoId, programaId, " usd "), CancellationToken.None);

        // Assert
        resultado.Should().Be(esperado);
    }

    // HU 40.1 (RF-40): Rechaza códigos de moneda que no sean ISO 4217 de 3 letras con ConsultaInvalidaException (400 RFC 7807).
    [Theory]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("123")]
    [InlineData("U$D")]
    public async Task ObtenerIndicadores_ConMonedaInvalida_LanzaConsultaInvalidaSinConsultarBase(string monedaInvalida)
    {
        // Arrange (Dummy del puerto de lectura: no debe invocarse)
        var lectura = Substitute.For<IIndicadoresDireccionLectura>();
        var sut = CrearSut(lectura);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerIndicadoresDireccionQuery(Moneda: monedaInvalida), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConsultaInvalidaException>();
        lectura.ReceivedCalls().Should().BeEmpty();
    }

    // HU 40.1 (RF-40): El resumen global agrega conteos, calcula tasa global sobre totales y agrupa finanzas por moneda.
    [Fact]
    public void ConstruirPanel_ConMultiplesProgramasYMonedas_CalculaResumenGlobalYOrdenDeterminista()
    {
        // Arrange
        var periodoA = new Guid("11111111-1111-1111-1111-111111111111");
        var programaA = new Guid("22222222-2222-2222-2222-222222222222");
        var programaB = new Guid("33333333-3333-3333-3333-333333333333");
        var itemB = new IndicadorDireccionItemDto(
            Guid.NewGuid(),
            programaB,
            periodoA,
            PostulantesRecibidos: 10,
            PostulantesActivosCiclo: 9,
            BecasActivadas: 2,
            TasaAprobacionPorcentaje: 20.00m,
            BecariosEnRiesgoIncumplimiento: 1,
            [
                new PresupuestoIndicadorMonedaDto("VES", 2000m, 500m, 0m, 1500m, 25.00m),
                new PresupuestoIndicadorMonedaDto("USD", 1000m, 250m, 100m, 650m, 25.00m),
            ],
            _fechaFija.AddMinutes(5));
        var itemA = new IndicadorDireccionItemDto(
            Guid.NewGuid(),
            programaA,
            periodoA,
            PostulantesRecibidos: 30,
            PostulantesActivosCiclo: 28,
            BecasActivadas: 10,
            TasaAprobacionPorcentaje: 33.33m,
            BecariosEnRiesgoIncumplimiento: 2,
            [
                new PresupuestoIndicadorMonedaDto("USD", 3000m, 1750m, 0m, 1250m, 58.33m),
            ],
            _fechaFija.AddMinutes(15));

        // Act
        var panel = PanelIndicadoresDireccionDto.Construir(
            [itemB, itemA],
            new FiltrosIndicadoresDireccionDto(periodoA, null, null));

        // Assert
        panel.Indicadores.Select(i => i.ProgramaBecaId).Should().ContainInOrder(programaA, programaB);
        panel.Indicadores[1].PresupuestosPorMoneda.Select(p => p.Moneda).Should().ContainInOrder("USD", "VES");
        panel.ResumenGlobal.PostulantesRecibidos.Should().Be(40);
        panel.ResumenGlobal.PostulantesActivosCiclo.Should().Be(37);
        panel.ResumenGlobal.BecasActivadas.Should().Be(12);
        panel.ResumenGlobal.TasaAprobacionPorcentaje.Should().Be(30.00m);
        panel.ResumenGlobal.BecariosEnRiesgoIncumplimiento.Should().Be(3);
        panel.ResumenGlobal.UltimaActualizacionTiempoRealUtc.Should().Be(_fechaFija.AddMinutes(15));
        panel.ResumenGlobal.TotalesFinancierosPorMoneda.Should().HaveCount(2);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[0].Should().Be(
            new PresupuestoIndicadorMonedaDto("USD", 4000m, 2000m, 100m, 1900m, 50.00m));
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[1].Should().Be(
            new PresupuestoIndicadorMonedaDto("VES", 2000m, 500m, 0m, 1500m, 25.00m));
    }

    // HU 40.1 (RF-40): Cuando no existen filas coincidentes devuelve contadores en cero y última actualización nula.
    [Fact]
    public void ConstruirPanel_SinDatos_RetornaCerosYUltimaActualizacionNula()
    {
        // Arrange / Act
        var panel = PanelIndicadoresDireccionDto.Construir([], new FiltrosIndicadoresDireccionDto(null, null, null));

        // Assert
        panel.Indicadores.Should().BeEmpty();
        panel.ResumenGlobal.PostulantesRecibidos.Should().Be(0);
        panel.ResumenGlobal.PostulantesActivosCiclo.Should().Be(0);
        panel.ResumenGlobal.BecasActivadas.Should().Be(0);
        panel.ResumenGlobal.TasaAprobacionPorcentaje.Should().Be(0.00m);
        panel.ResumenGlobal.BecariosEnRiesgoIncumplimiento.Should().Be(0);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda.Should().BeEmpty();
        panel.ResumenGlobal.UltimaActualizacionTiempoRealUtc.Should().BeNull();
    }
}
