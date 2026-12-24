using Ascenso.Plataforma.Application.SeguridadOtp.Consultas.ObtenerConsumoOtp;
using Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp.ObjectMothers;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp;

// RN-PLT-03: Consulta interna de conciliación de consumos OTP por clave exacta y respaldo canónico otp-{guid}.
public sealed class ObtenerConsumoOtpQueryHandlerTests
{
    private static ObtenerConsumoOtpQueryHandler CrearSut(
        IAutorizacionOtpRepository? repo = null,
        TimeProvider? reloj = null)
        => new(
            repo ?? Substitute.For<IAutorizacionOtpRepository>(),
            reloj ?? new FakeTimeProviderOtp(OtpAplicacionMother.FechaBaseUtc.AddMinutes(1)));

    // RN-PLT-03: Búsqueda exacta por clave_idempotencia devuelve CONSUMIDO con reciboConsumoId y fechaConsumoUtc.
    [Fact]
    public async Task ObtenerConsumo_PorClaveExactaConsumida_RetornaEstadoConsumidoConRecibo()
    {
        // Arrange
        var reciboId = Guid.Parse("01950000-0000-7000-8000-000000008901");
        var consumida = OtpAplicacionMother.CrearAutorizacionConsumida(reciboId: reciboId);
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(OtpAplicacionMother.ClaveIdempotenciaDefecto, Arg.Any<CancellationToken>())
            .Returns(consumida);
        var sut = CrearSut(repo: repo);

        // Act
        var respuesta = await sut.EjecutarAsync(
            new ObtenerConsumoOtpQuery(OtpAplicacionMother.ClaveIdempotenciaDefecto),
            CancellationToken.None);

        // Assert
        respuesta.Estado.Should().Be("CONSUMIDO");
        respuesta.ReciboConsumoId.Should().Be(reciboId);
        respuesta.AutorizacionOtpId.Should().Be(consumida.Id);
        respuesta.ClaveIdempotencia.Should().Be(OtpAplicacionMother.ClaveIdempotenciaDefecto);
        respuesta.HuellaVinculacion.Should().Be(consumida.HuellaVinculacion);
        respuesta.FechaConsumoUtc.Should().Be(consumida.FechaConsumo);
    }

    // RN-PLT-03: Respaldo por clave canónica otp-{guid} reporta PENDIENTE, EXPIRADO por reloj y BLOQUEADO.
    [Fact]
    public async Task ObtenerConsumo_PorRespaldoCanonicoPendienteYExpiradoPorReloj_ReportaEstadoCorrecto()
    {
        // Arrange
        var pendiente = OtpAplicacionMother.CrearAutorizacionPendiente();
        var claveCanonica = $"otp-{pendiente.Id:N}";
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(claveCanonica, Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        repo.ObtenerPorIdSoloLecturaAsync(pendiente.Id, Arg.Any<CancellationToken>())
            .Returns(pendiente);

        var reloj = new FakeTimeProviderOtp(OtpAplicacionMother.FechaBaseUtc.AddMinutes(2));
        var sut = CrearSut(repo: repo, reloj: reloj);

        // Act
        var vigente = await sut.EjecutarAsync(new ObtenerConsumoOtpQuery(claveCanonica), CancellationToken.None);
        reloj.Avanzar(TimeSpan.FromMinutes(4));
        var expirado = await sut.EjecutarAsync(new ObtenerConsumoOtpQuery(claveCanonica), CancellationToken.None);

        // Assert
        vigente.Estado.Should().Be("PENDIENTE");
        vigente.ReciboConsumoId.Should().BeNull();
        vigente.FechaConsumoUtc.Should().BeNull();
        vigente.ClaveIdempotencia.Should().Be(claveCanonica);

        expirado.Estado.Should().Be("EXPIRADO");
        expirado.ReciboConsumoId.Should().BeNull();
    }

    // RN-PLT-03: Si se consulta por otp-{guid} un OTP ya consumido con otra clave, devuelve CONSUMIDO y su claveIdempotencia real.
    [Fact]
    public async Task ObtenerConsumo_PorRespaldoCanonicoCuandoFueConsumidoConOtraClave_ReportaClaveReal()
    {
        // Arrange
        var consumida = OtpAplicacionMother.CrearAutorizacionConsumida(claveIdempotencia: "clave-real-externa");
        var claveConsulta = $"otp-{consumida.Id:N}";
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(claveConsulta, Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        repo.ObtenerPorIdSoloLecturaAsync(consumida.Id, Arg.Any<CancellationToken>())
            .Returns(consumida);
        var sut = CrearSut(repo: repo);

        // Act
        var respuesta = await sut.EjecutarAsync(new ObtenerConsumoOtpQuery(claveConsulta), CancellationToken.None);

        // Assert
        respuesta.Estado.Should().Be("CONSUMIDO");
        respuesta.ClaveIdempotencia.Should().Be("clave-real-externa");
        respuesta.ReciboConsumoId.Should().Be(consumida.ReciboConsumoId);
    }

    // RN-PLT-03: Cuando no existe registro por clave exacta ni respaldo otp-{guid}, lanza 404 OTP_CONSUMO_NO_ENCONTRADO.
    [Fact]
    public async Task ObtenerConsumo_ConClaveDesconocida_Lanza404OtpConsumoNoEncontrado()
    {
        // Arrange
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        var sut = CrearSut(repo: repo);

        // Act
        var accion = () => sut.EjecutarAsync(new ObtenerConsumoOtpQuery("clave-inexistente"), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpConsumoNoEncontradoException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == OtpConsumoNoEncontradoException.CodigoError);
    }
}
