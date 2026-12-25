using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using FluentAssertions;

namespace Ascenso.Auditoria.Domain.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1): Reglas de precisión decimal, moneda ISO 4217 y saldo disponible en IndicadorDireccionPresupuesto.
public sealed class IndicadorDireccionPresupuestoTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionMother.FechaBase;

    // HU 40.1 (RF-40): Al crear un presupuesto normaliza el código ISO 4217 a mayúsculas.
    [Fact]
    public void Crear_ConMonedaValidaEnMinusculas_NormalizaAMayusculas()
    {
        // Arrange / Act
        var presupuesto = IndicadoresDireccionMother.PresupuestoInicial(moneda: " usd ");

        // Assert
        presupuesto.Moneda.Should().Be("USD");
        presupuesto.PresupuestoGestionado.Should().Be(0m);
        presupuesto.PresupuestoEjecutado.Should().Be(0m);
        presupuesto.PresupuestoComprometido.Should().Be(0m);
        presupuesto.PresupuestoDisponible.Should().Be(0m);
    }

    // HU 40.1 (RF-40): Rechaza códigos de moneda que no sean ISO 4217 de exactamente tres letras ASCII.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("123")]
    [InlineData("U$D")]
    public void Crear_ConMonedaInvalida_LanzaIndicadorDireccionInvalidoException(string monedaInvalida)
    {
        // Arrange
        var accion = () => IndicadoresDireccionMother.PresupuestoInicial(moneda: monedaInvalida);

        // Act / Assert
        accion.Should()
            .Throw<IndicadorDireccionInvalidoException>()
            .Which.Campo.Should().Be("moneda");
    }

    // HU 40.1 (RF-40): Calcula disponible = max(0, gestionado - ejecutado - comprometido) tras asignaciones, desembolsos y reversiones.
    [Fact]
    public void RegistrarMovimientosPresupuestarios_EnSecuencia_CalculaDisponibleExacto()
    {
        // Arrange
        var presupuesto = IndicadoresDireccionMother.PresupuestoInicial(moneda: "USD");

        // Act
        presupuesto.RegistrarPresupuestoAsignado(1000.00m, _fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));
        presupuesto.AplicarDeltaComprometido(150.00m, _fechaBase.AddMinutes(2), _fechaBase.AddMinutes(2));
        presupuesto.RegistrarDesembolsoConfirmado(400.00m, _fechaBase.AddMinutes(3), _fechaBase.AddMinutes(3));
        presupuesto.RegistrarDesembolsoRevertido(125.50m, _fechaBase.AddMinutes(4), _fechaBase.AddMinutes(4));

        // Assert
        presupuesto.PresupuestoGestionado.Should().Be(1000.00m);
        presupuesto.PresupuestoComprometido.Should().Be(150.00m);
        presupuesto.PresupuestoEjecutado.Should().Be(274.50m);
        presupuesto.PresupuestoDisponible.Should().Be(575.50m);
        presupuesto.Version.Should().Be(5);
    }

    // HU 40.1 (RF-40): Ni el ejecutado tras reversión ni el disponible tras sobre-ejecución descienden por debajo de 0.00.
    [Fact]
    public void RegistrarDesembolsoYReversion_EnValoresLimite_ConservaPisoEnCero()
    {
        // Arrange
        var presupuesto = IndicadoresDireccionMother.PresupuestoInicial(moneda: "VES");
        presupuesto.RegistrarPresupuestoAsignado(500.00m, _fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));

        // Act
        presupuesto.RegistrarDesembolsoConfirmado(700.00m, _fechaBase.AddMinutes(2), _fechaBase.AddMinutes(2));
        var disponibleConSobreEjecucion = presupuesto.PresupuestoDisponible;
        presupuesto.RegistrarDesembolsoRevertido(900.00m, _fechaBase.AddMinutes(3), _fechaBase.AddMinutes(3));

        // Assert
        disponibleConSobreEjecucion.Should().Be(0.00m);
        presupuesto.PresupuestoEjecutado.Should().Be(0.00m);
        presupuesto.PresupuestoDisponible.Should().Be(500.00m);
    }

    // HU 40.1 (RF-40): Rechaza montos menores o iguales a cero en cualquier movimiento monetario.
    [Theory]
    [InlineData(0)]
    [InlineData(-10.50)]
    public void RegistrarPresupuestoAsignado_ConMontoNoPositivo_LanzaIndicadorDireccionInvalidoException(decimal montoInvalido)
    {
        // Arrange
        var presupuesto = IndicadoresDireccionMother.PresupuestoInicial();
        var accion = () => presupuesto.RegistrarPresupuestoAsignado(montoInvalido, _fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));

        // Act / Assert
        accion.Should()
            .Throw<IndicadorDireccionInvalidoException>()
            .Which.Campo.Should().Be("monto");
    }

    // HU 40.1 (RF-40): El porcentaje ejecutado se redondea a dos decimales y queda acotado a [0, 100].
    [Theory]
    [InlineData(0, 0, 0.00)]
    [InlineData(100, 0, 0.00)]
    [InlineData(250, 1000, 25.00)]
    [InlineData(100, 300, 33.33)]
    [InlineData(1200, 1000, 100.00)]
    public void CalcularPorcentajeEjecutado_ConParticionesYLimites_RetornaPorcentajeAcotado(
        decimal ejecutado,
        decimal gestionado,
        decimal esperado)
    {
        // Arrange / Act
        var porcentaje = IndicadorDireccionPresupuesto.CalcularPorcentajeEjecutado(ejecutado, gestionado);

        // Assert
        porcentaje.Should().Be(esperado);
    }
}
