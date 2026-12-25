using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using FluentAssertions;

namespace Ascenso.Auditoria.Domain.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1 / DEC-03): Anti-doble-conteo de activación, exclusión DEC-03, SUSPENDIDA y riesgo fuera de orden.
public sealed class EstadoBecaIndicadorTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionMother.FechaBase;

    // HU 40.1 (RF-40): BECA_ACTIVADA y HechoHistorialBecario(ACTIVA) solo incrementan becas_activadas una vez.
    [Fact]
    public void AplicarActivacionYHistorialActiva_SobreMismaBeca_IncrementaUnaSolaVez()
    {
        // Arrange
        var postulanteId = Guid.NewGuid();
        var beca = EstadoBecaIndicador.CrearInicial(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            EstadoBecaIndicador.EstadoOtorgada,
            fueActivada: false,
            fechaUltimoEstadoBecaUtc: null);

        // Act
        var primerResultado = beca.AplicarActivacion(null, _fechaBase.AddMinutes(1));
        var segundoResultado = beca.AplicarCambioEstadoHistorial(
            EstadoBecaIndicador.EstadoActiva,
            postulanteId,
            _fechaBase.AddMinutes(2));

        // Assert
        primerResultado.Should().Be(new ResultadoCambioEstadoBeca(1, 0, true));
        segundoResultado.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.FueActivada.Should().BeTrue();
        beca.EstadoBeca.Should().Be(EstadoBecaIndicador.EstadoActiva);
        beca.PostulanteEstudianteId.Should().Be(postulanteId);
    }

    // HU 40.1 (RF-40 / DEC-03): Un cierre de oferta sin activación previa se excluye de activadas y de riesgo.
    [Fact]
    public void AplicarCambioEstadoHistorial_CuandoOfertaSeCierraSinActivarse_CumpleDec03ConDeltasEnCero()
    {
        // Arrange
        var beca = IndicadoresDireccionMother.BecaOtorgada();

        // Act
        var resultadoRevocada = beca.AplicarCambioEstadoHistorial(
            EstadoBecaIndicador.EstadoRevocada,
            beca.PostulanteEstudianteId,
            _fechaBase.AddMinutes(5));
        var resultadoFinalizada = beca.AplicarFinalizacionReportable(_fechaBase.AddMinutes(6));

        // Assert
        resultadoRevocada.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        resultadoFinalizada.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.FueActivada.Should().BeFalse();
        beca.EnRiesgoIncumplimiento.Should().BeFalse();
    }

    // HU 40.1 (RF-40): Múltiples señales negativas sobre la misma beca incrementan el riesgo una sola vez.
    [Fact]
    public void RegistrarSenialRiesgo_ConMultiplesSenialesConsecutivas_IncrementaUnaSolaVez()
    {
        // Arrange
        var beca = IndicadoresDireccionMother.BecaActivada();

        // Act
        var primera = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoEntregaTardia, _fechaBase.AddMinutes(1));
        var segunda = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoNoCumpleCondiciones, _fechaBase.AddMinutes(2));
        var tercera = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoConsecuencia("llamado_atencion"), _fechaBase.AddMinutes(3));

        // Assert
        primera.Should().Be(new ResultadoCambioEstadoBeca(0, 1, true));
        segunda.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        tercera.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.EnRiesgoIncumplimiento.Should().BeTrue();
        beca.UltimoMotivoRiesgo.Should().Be("CONSECUENCIA_LLAMADO_ATENCION");
    }

    // HU 40.1 (RF-40): Al pasar a SUSPENDIDA y luego reactivarse se conserva la marca de riesgo sin descontarla.
    [Fact]
    public void AplicarCambioEstadoHistorial_CuandoPasaASuspendida_ConservaMarcaDeRiesgo()
    {
        // Arrange
        var beca = IndicadoresDireccionMother.BecaActivada();
        beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoNoCumpleCondiciones, _fechaBase.AddMinutes(5));

        // Act
        var alSuspender = beca.AplicarCambioEstadoHistorial(
            EstadoBecaIndicador.EstadoSuspendida,
            beca.PostulanteEstudianteId,
            _fechaBase.AddMinutes(10));
        var alReactivar = beca.AplicarCambioEstadoHistorial(
            EstadoBecaIndicador.EstadoActiva,
            beca.PostulanteEstudianteId,
            _fechaBase.AddMinutes(20));

        // Assert
        alSuspender.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        alReactivar.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.EnRiesgoIncumplimiento.Should().BeTrue();
        beca.EstadoBeca.Should().Be(EstadoBecaIndicador.EstadoActiva);
    }

    // HU 40.1 (RF-40): Una evaluación favorable anterior a la última señal de riesgo no la limpia; una más reciente sí la descuenta.
    [Fact]
    public void RegistrarEvaluacionFavorable_ConEventosFueraDeOrden_SoloLimpiaSiEsMasReciente()
    {
        // Arrange
        var beca = IndicadoresDireccionMother.BecaActivada();
        var t1 = _fechaBase.AddMinutes(10);
        var t2 = _fechaBase.AddMinutes(20);
        var t3 = _fechaBase.AddMinutes(30);
        beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoNoCumpleCondiciones, t2);

        // Act
        var obsoleta = beca.RegistrarEvaluacionFavorable(t1);
        var vigente = beca.RegistrarEvaluacionFavorable(t3);
        var senialTardiaObsoleta = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoEntregaTardia, t2.AddMinutes(1));

        // Assert
        obsoleta.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        vigente.Should().Be(new ResultadoCambioEstadoBeca(0, -1, true));
        senialTardiaObsoleta.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.EnRiesgoIncumplimiento.Should().BeFalse();
        beca.UltimoMotivoRiesgo.Should().BeNull();
        beca.FechaUltimaSenialRiesgoUtc.Should().Be(t3);
    }

    // HU 40.1 (RF-40): Al alcanzar cualquier estado terminal se descuenta el riesgo activo y se bloquean nuevas señales.
    [Theory]
    [InlineData(EstadoBecaIndicador.EstadoRevocada)]
    [InlineData(EstadoBecaIndicador.EstadoConcluida)]
    [InlineData(EstadoBecaIndicador.EstadoRenovada)]
    [InlineData(EstadoBecaIndicador.EstadoBecaFinalizada)]
    public void AplicarEstadoTerminal_CuandoBecaEstabaEnRiesgo_DescuentaRiesgoYBloqueaNuevasSeniales(string estadoTerminal)
    {
        // Arrange
        var beca = IndicadoresDireccionMother.BecaActivada();
        beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoNoCumpleCondiciones, _fechaBase.AddMinutes(5));

        // Act
        var alFinalizar = beca.AplicarCambioEstadoHistorial(estadoTerminal, beca.PostulanteEstudianteId, _fechaBase.AddMinutes(10));
        var senialPosterior = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoEntregaTardia, _fechaBase.AddMinutes(15));

        // Assert
        alFinalizar.Should().Be(new ResultadoCambioEstadoBeca(0, -1, true));
        senialPosterior.Should().Be(new ResultadoCambioEstadoBeca(0, 0, false));
        beca.EnRiesgoIncumplimiento.Should().BeFalse();
        beca.EstadoBeca.Should().Be(estadoTerminal);
    }

    // HU 40.1 (RF-40): Una activación que llega tarde tras un estado terminal consolida FueActivada sin revertir el estado terminal.
    [Fact]
    public void AplicarActivacion_CuandoLlegaDespuesDeEstadoTerminalMasReciente_SumaActivadaSinRevertirEstado()
    {
        // Arrange
        var beca = EstadoBecaIndicador.CrearInicial(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            EstadoBecaIndicador.EstadoBecaFinalizada,
            fueActivada: false,
            fechaUltimoEstadoBecaUtc: _fechaBase.AddMinutes(20));

        // Act
        var resultado = beca.AplicarActivacion(Guid.NewGuid(), _fechaBase.AddMinutes(5));

        // Assert
        resultado.Should().Be(new ResultadoCambioEstadoBeca(1, 0, true));
        beca.FueActivada.Should().BeTrue();
        beca.EstadoBeca.Should().Be(EstadoBecaIndicador.EstadoBecaFinalizada);
    }

    // HU 40.1 (RF-40): El arranque desde contexto del historial conserva FueActivada en false hasta recibir la activación real.
    [Fact]
    public void CrearDesdeContextoHistorial_PermiteRegistrarRiesgoYSumarActivacionPosteriorSinDobleConteo()
    {
        // Arrange
        var beca = EstadoBecaIndicador.CrearDesdeContextoHistorial(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        // Act
        var riesgo = beca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoEntregaTardia, _fechaBase.AddMinutes(1));
        var activacion = beca.AplicarActivacion(beca.PostulanteEstudianteId, _fechaBase.AddMinutes(2));

        // Assert
        riesgo.Should().Be(new ResultadoCambioEstadoBeca(0, 1, true));
        activacion.Should().Be(new ResultadoCambioEstadoBeca(1, 0, true));
        beca.FueActivada.Should().BeTrue();
        beca.EnRiesgoIncumplimiento.Should().BeTrue();
    }
}
