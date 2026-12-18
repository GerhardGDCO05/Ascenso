using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.2): Invariantes y normalización del agregado ConfiguracionRecordatorio.
public sealed class ConfiguracionRecordatorioTests
{
    // HU 31.2 (RF-31): El valor por defecto de dominio es exactamente [5, 2].
    [Fact]
    public void DiasAnticipacionPorDefecto_DebeSerCincoYDos()
    {
        // Arrange & Act
        var defecto = ConfiguracionRecordatorio.DiasAnticipacionPorDefecto;

        // Assert
        defecto.Should().Equal(5, 2);
    }

    // HU 31.2 (RF-31): Crear ordena los días de forma descendente y mantiene ExcluirSiCumplido en true.
    [Fact]
    public void Crear_ConDiasDesordenadosValidos_OrdenaDescendenteYActivaExclusionSiCumplido()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var configuracion = ComunicacionComiteMother.CrearConfiguracion(
            dias: [1, 30, 5, 2],
            activo: true,
            ahoraUtc: reloj.GetUtcNow());

        // Assert
        configuracion.DiasAnticipacion.Should().Equal(30, 5, 2, 1);
        configuracion.ExcluirSiCumplido.Should().BeTrue();
        configuracion.Activo.Should().BeTrue();
        configuracion.Canal.Should().Be(CanalNotificacion.CorreoEInterna);
    }

    // HU 31.2 (RF-31): Rechaza lista vacía, valores fuera del rango 1–30 y duplicados.
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { -1, 5 })]
    [InlineData(new[] { 31 })]
    [InlineData(new[] { 5, 5 })]
    public void Crear_ConDiasInvalidos_LanzaDiasAnticipacionInvalidos(int[] diasInvalidos)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => ComunicacionComiteMother.CrearConfiguracion(
            dias: diasInvalidos,
            ahoraUtc: reloj.GetUtcNow());

        // Assert
        var ex = accion.Should().Throw<DiasAnticipacionInvalidosException>().Which;
        ex.Codigo.Should().Be(DiasAnticipacionInvalidosException.CodigoError);
        ex.EstadoHttp.Should().Be(400);
    }

    // HU 31.2 (RF-31): Rechaza programaBecaId vacío al crear la configuración.
    [Fact]
    public void Crear_ConProgramaVacio_LanzaNotificacionComiteInvalida()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => ConfiguracionRecordatorio.Crear(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            Guid.Empty,
            TipoPlazoVencimiento.EvaluacionComite,
            [5, 2],
            true,
            ComunicacionComiteMother.CoordinadorId,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU 31.2 (RF-31): ActualizarDias reemplaza los días ordenados, cambia activo e incrementa versión.
    [Fact]
    public void ActualizarDias_ConValoresValidos_ActualizaEstadoEIncrementaVersion()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var configuracion = ComunicacionComiteMother.CrearConfiguracion(dias: [5, 2], activo: true, ahoraUtc: reloj.GetUtcNow());
        reloj.Avanzar(TimeSpan.FromHours(1));

        // Act
        configuracion.ActualizarDias([3, 7], activo: false, ComunicacionComiteMother.CoordinadorId, reloj.GetUtcNow());

        // Assert
        configuracion.DiasAnticipacion.Should().Equal(7, 3);
        configuracion.Activo.Should().BeFalse();
        configuracion.ExcluirSiCumplido.Should().BeTrue();
        configuracion.Version.Should().Be(2);
    }

    // HU 31.2 (RF-31): CorrespondeEnviarRecordatorio exige configuración activa y coincidencia exacta de días.
    [Theory]
    [InlineData(true, 5, true)]
    [InlineData(true, 4, false)]
    [InlineData(false, 5, false)]
    public void CorrespondeEnviarRecordatorio_EvaluaEstadoActivoYCoincidenciaDeDias(
        bool activo,
        int diasRestantes,
        bool esperado)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var configuracion = ComunicacionComiteMother.CrearConfiguracion(dias: [5, 2], activo: activo, ahoraUtc: reloj.GetUtcNow());

        // Act
        var corresponde = configuracion.CorrespondeEnviarRecordatorio(diasRestantes);

        // Assert
        corresponde.Should().Be(esperado);
    }
}
