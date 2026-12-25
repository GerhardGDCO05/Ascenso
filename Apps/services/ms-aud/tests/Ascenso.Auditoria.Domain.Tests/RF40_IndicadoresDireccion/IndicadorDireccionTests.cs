using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using FluentAssertions;

namespace Ascenso.Auditoria.Domain.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1): Reglas de cálculo, acotación [0, 100] y trazabilidad del agregado IndicadorDireccion.
public sealed class IndicadorDireccionTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionMother.FechaBase;

    // HU 40.1 (RF-40): La tasa de aprobación se redondea a dos decimales y queda acotada al rango [0, 100].
    [Theory]
    [InlineData(0, 0, 0.00)]
    [InlineData(3, 0, 0.00)]
    [InlineData(0, 5, 0.00)]
    [InlineData(1, 2, 50.00)]
    [InlineData(1, 3, 33.33)]
    [InlineData(2, 3, 66.67)]
    [InlineData(5, 5, 100.00)]
    [InlineData(7, 5, 100.00)]
    [InlineData(-1, 5, 0.00)]
    public void CalcularTasaAprobacion_ConParticionesYLimites_RetornaPorcentajeAcotado(
        long becasActivadas,
        long postulantesRecibidos,
        decimal esperado)
    {
        // Arrange / Act
        var tasa = IndicadorDireccion.CalcularTasaAprobacion(becasActivadas, postulantesRecibidos);

        // Assert
        tasa.Should().Be(esperado);
    }

    // HU 40.1 (RF-40): Crear un indicador sin programa o periodo válidos lanza IndicadorDireccionInvalidoException.
    [Fact]
    public void Crear_ConProgramaVacio_LanzaIndicadorDireccionInvalidoException()
    {
        // Arrange
        var accion = () => IndicadorDireccion.Crear(Guid.Empty, Guid.NewGuid(), _fechaBase, _fechaBase);

        // Act / Assert
        accion.Should()
            .Throw<IndicadorDireccionInvalidoException>()
            .Which.Codigo.Should().Be(IndicadorDireccionInvalidoException.CodigoError);
    }

    // HU 40.1 (RF-40): Al registrar postulaciones y activaciones se recalculan tasa, versión y última marca temporal.
    [Fact]
    public void RegistrarPostulacionYActivacion_EnSecuencia_RecalculaTasaYConservaFechaMaxima()
    {
        // Arrange
        var indicador = IndicadoresDireccionMother.IndicadorInicial(fechaEventoUtc: _fechaBase, fechaProcesamientoUtc: _fechaBase);
        var fechaPosterior = _fechaBase.AddMinutes(10);
        var fechaAnterior = _fechaBase.AddMinutes(-5);

        // Act
        indicador.RegistrarPostulacionRecibida(_fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));
        indicador.RegistrarPostulacionRecibida(fechaPosterior, fechaPosterior);
        indicador.RegistrarBecaActivada(fechaAnterior, fechaPosterior.AddMinutes(1));

        // Assert
        indicador.PostulantesRecibidos.Should().Be(2);
        indicador.PostulantesActivosCiclo.Should().Be(2);
        indicador.BecasActivadas.Should().Be(1);
        indicador.TasaAprobacionPorcentaje.Should().Be(50.00m);
        indicador.UltimaActualizacionTiempoReal.Should().Be(fechaPosterior);
        indicador.Version.Should().Be(4);
    }

    // HU 40.1 (RF-40): Si llegan más activaciones que postulaciones recibidas, la tasa queda acotada a 100.00.
    [Fact]
    public void RegistrarBecaActivada_CuandoSuperaPostulantesRecibidos_AcotaTasaEnCien()
    {
        // Arrange
        var indicador = IndicadoresDireccionMother.IndicadorInicial();
        indicador.RegistrarPostulacionRecibida(_fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));

        // Act
        indicador.RegistrarBecaActivada(_fechaBase.AddMinutes(2), _fechaBase.AddMinutes(2));
        indicador.RegistrarBecaActivada(_fechaBase.AddMinutes(3), _fechaBase.AddMinutes(3));

        // Assert
        indicador.PostulantesRecibidos.Should().Be(1);
        indicador.BecasActivadas.Should().Be(2);
        indicador.TasaAprobacionPorcentaje.Should().Be(100.00m);
    }

    // HU 40.1 (RF-40): Los contadores de riesgo y postulantes activos jamás descienden por debajo de cero.
    [Fact]
    public void AplicarDeltas_CuandoExcedenContadorActual_MantienePisoEnCero()
    {
        // Arrange
        var indicador = IndicadoresDireccionMother.IndicadorInicial();
        indicador.RegistrarPostulacionRecibida(_fechaBase.AddMinutes(1), _fechaBase.AddMinutes(1));
        indicador.AplicarDeltaBecariosEnRiesgo(1, _fechaBase.AddMinutes(2), _fechaBase.AddMinutes(2));

        // Act
        indicador.AplicarDeltaPostulantesActivos(-5, _fechaBase.AddMinutes(3), _fechaBase.AddMinutes(3));
        indicador.AplicarDeltaBecariosEnRiesgo(-3, _fechaBase.AddMinutes(4), _fechaBase.AddMinutes(4));

        // Assert
        indicador.PostulantesActivosCiclo.Should().Be(0);
        indicador.PostulantesRecibidos.Should().Be(1);
        indicador.BecariosEnRiesgoIncumplimiento.Should().Be(0);
    }

    // HU 40.1 (RF-40): Un delta cero no altera la versión ni el estado del agregado.
    [Fact]
    public void AplicarDeltaBecariosEnRiesgo_ConDeltaCero_NoIncrementaVersion()
    {
        // Arrange
        var indicador = IndicadoresDireccionMother.IndicadorInicial();
        var versionInicial = indicador.Version;

        // Act
        indicador.AplicarDeltaBecariosEnRiesgo(0, _fechaBase.AddMinutes(5), _fechaBase.AddMinutes(5));
        indicador.AplicarDeltaPostulantesActivos(0, _fechaBase.AddMinutes(6), _fechaBase.AddMinutes(6));

        // Assert
        indicador.Version.Should().Be(versionInicial);
    }
}
