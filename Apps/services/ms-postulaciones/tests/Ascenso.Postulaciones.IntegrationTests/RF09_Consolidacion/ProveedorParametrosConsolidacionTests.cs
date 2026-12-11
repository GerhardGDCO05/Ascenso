using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.1): Integración de ProveedorParametrosConsolidacionConfigurado con ConsolidacionOptions y validaciones de contrato.
public sealed class ProveedorParametrosConsolidacionTests
{
    // HU 9.1 (RF-09 / RN-POS-07): Sin sobrescritura en ConsolidacionOptions, retorna el mínimo de 2 evaluadores y umbral de 20.00 puntos.
    [Fact]
    public async Task ObtenerParametros_ConOpcionesPorDefecto_RetornaParametrosPorDefecto()
    {
        // Arrange
        var sut = CrearSut(new ConsolidacionOptions());

        // Act
        var parametros = await sut.ObtenerParametrosAsync(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        parametros.EvaluadoresMinimosRequeridos.Should().Be(ParametrosConsolidacion.EvaluadoresMinimosPorDefecto);
        parametros.UmbralDiscrepanciaPuntos.Should().Be(ParametrosConsolidacion.UmbralDiscrepanciaPorDefecto);
    }

    // HU 9.1 (RF-09 / RN-POS-07): Valores personalizados en ConsolidacionOptions se propagan al Value Object ParametrosConsolidacion.
    [Fact]
    public async Task ObtenerParametros_ConOpcionesPersonalizadas_RetornaParametrosConfigurados()
    {
        // Arrange
        var sut = CrearSut(new ConsolidacionOptions
        {
            EvaluadoresMinimosRequeridos = 3,
            UmbralDiscrepanciaPuntos = 15.50m
        });

        // Act
        var parametros = await sut.ObtenerParametrosAsync(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        parametros.EvaluadoresMinimosRequeridos.Should().Be(3);
        parametros.UmbralDiscrepanciaPuntos.Should().Be(15.50m);
    }

    // HU 9.1 (RF-09): Opciones nulas, identificadores vacíos o parámetros de negocio inválidos lanzan excepciones de contrato o dominio.
    [Fact]
    public async Task ObtenerParametros_ConOpcionesOIdentificadoresInvalidos_LanzaExcepcionEsperada()
    {
        // Arrange
        var ctorNulo = () => new ProveedorParametrosConsolidacionConfigurado(null!);
        var sutValido = CrearSut(new ConsolidacionOptions());
        var sutInvalido = CrearSut(new ConsolidacionOptions
        {
            EvaluadoresMinimosRequeridos = 1,
            UmbralDiscrepanciaPuntos = 20.00m
        });

        // Act & Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => sutValido.ObtenerParametrosAsync(Guid.Empty, UuidV7.Nuevo()))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => sutValido.ObtenerParametrosAsync(UuidV7.Nuevo(), Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => sutInvalido.ObtenerParametrosAsync(UuidV7.Nuevo(), UuidV7.Nuevo()))
            .Should().ThrowAsync<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Si el CancellationToken ya está cancelado, lanza OperationCanceledException.
    [Fact]
    public async Task ObtenerParametros_ConTokenCancelado_LanzaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var sut = CrearSut(new ConsolidacionOptions());

        // Act
        var accion = () => sut.ObtenerParametrosAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    private static ProveedorParametrosConsolidacionConfigurado CrearSut(ConsolidacionOptions opciones)
        => new(Options.Create(opciones));
}
