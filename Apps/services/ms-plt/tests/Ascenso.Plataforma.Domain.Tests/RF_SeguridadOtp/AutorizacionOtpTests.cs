using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Servicios;
using Ascenso.Plataforma.Domain.Tests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF_SeguridadOtp;

// RN-PLT-03: Ciclo de vida, invariantes y máquina de estados del agregado raíz AutorizacionOTP.
public sealed class AutorizacionOtpTests
{
    // RN-PLT-03: Emitir crea autorización PENDIENTE con vigencia exacta de 5 min UTC, max 3 intentos y huella normalizada.
    [Fact]
    public void Emitir_ConDatosValidos_CreaAutorizacionPendienteConVigenciaDeCincoMinutos()
    {
        // Arrange
        var otpId = Guid.Parse("01950000-0000-7000-8000-000000009601");
        var ahoraUtc = OtpMother.FechaBaseUtc;

        // Act
        var autorizacion = AutorizacionOTP.Emitir(
            otpId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            " desembolso ",
            OtpMother.RecursoId,
            " abcd1234 ",
            OtpMother.CodigoHashDefecto,
            ahoraUtc,
            OtpMother.UsuarioId,
            " 10.0.0.5 ");

        // Assert
        var huellaEsperada = CalculadorHuellaVinculacionOtp.Calcular(
            otpId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            "DESEMBOLSO",
            OtpMother.RecursoId,
            "ABCD1234");

        autorizacion.Id.Should().Be(otpId);
        autorizacion.Estado.Should().Be(EstadoOtp.Pendiente);
        autorizacion.Canal.Should().Be(CanalOtp.CorreoElectronico);
        autorizacion.RecursoTipo.Should().Be("DESEMBOLSO");
        autorizacion.HuellaPayload.Should().Be("ABCD1234");
        autorizacion.HuellaVinculacion.Should().Be(huellaEsperada);
        autorizacion.FechaGeneracion.Should().Be(ahoraUtc);
        autorizacion.FechaExpiracion.Should().Be(new DateTimeOffset(2026, 12, 20, 14, 5, 0, TimeSpan.Zero));
        autorizacion.IntentosFallidos.Should().Be(0);
        autorizacion.MaxIntentos.Should().Be(3);
        autorizacion.BloqueadoHasta.Should().BeNull();
        autorizacion.IpSolicitud.Should().Be("10.0.0.5");
        autorizacion.ReciboConsumoId.Should().BeNull();
        autorizacion.ClaveIdempotencia.Should().BeNull();
        autorizacion.FechaConsumo.Should().BeNull();
    }

    // RN-PLT-03: Intentos fallidos 1 y 2 incrementan el contador manteniendo estado PENDIENTE; el 3.° bloquea por 15 min UTC.
    [Fact]
    public void RegistrarIntentoFallido_TresVecesConsecutivas_BloqueaAlTercerIntentoPorQuinceMinutos()
    {
        // Arrange
        var autorizacion = OtpMother.CrearPendiente();
        var instante1 = OtpMother.FechaBaseUtc.AddSeconds(30);
        var instante2 = OtpMother.FechaBaseUtc.AddSeconds(60);
        var instante3 = OtpMother.FechaBaseUtc.AddSeconds(90);

        // Act
        var bloqueo1 = autorizacion.RegistrarIntentoFallido(instante1, UsuarioSistema.Id);
        var bloqueo2 = autorizacion.RegistrarIntentoFallido(instante2, UsuarioSistema.Id);
        var bloqueo3 = autorizacion.RegistrarIntentoFallido(instante3, UsuarioSistema.Id);

        // Assert
        bloqueo1.Should().BeFalse();
        bloqueo2.Should().BeFalse();
        bloqueo3.Should().BeTrue();
        autorizacion.IntentosFallidos.Should().Be(3);
        autorizacion.Estado.Should().Be(EstadoOtp.Bloqueada);
        autorizacion.BloqueadoHasta.Should().Be(new DateTimeOffset(2026, 12, 20, 14, 16, 30, TimeSpan.Zero));
        autorizacion.TieneBloqueoVigente(instante3.AddMinutes(14)).Should().BeTrue();
        autorizacion.TieneBloqueoVigente(instante3.AddMinutes(15)).Should().BeFalse();
    }

    // RN-PLT-03: Consumir exactamente en el límite de 5 minutos UTC es válido y asigna recibo, clave y fechaConsumo.
    [Fact]
    public void Consumir_EnElInstanteExactoDeExpiracion_TransicionaAConsumida()
    {
        // Arrange
        var autorizacion = OtpMother.CrearPendiente();
        var limiteExacto = new DateTimeOffset(2026, 12, 20, 14, 5, 0, TimeSpan.Zero);

        // Act
        autorizacion.Consumir(OtpMother.ReciboId, OtpMother.ClaveIdempotenciaDefecto, limiteExacto, UsuarioSistema.Id);

        // Assert
        autorizacion.Estado.Should().Be(EstadoOtp.Consumida);
        autorizacion.ReciboConsumoId.Should().Be(OtpMother.ReciboId);
        autorizacion.ClaveIdempotencia.Should().Be(OtpMother.ClaveIdempotenciaDefecto);
        autorizacion.FechaConsumo.Should().Be(limiteExacto);
    }

    // RN-PLT-03: Consumir después de 5 minutos UTC lanza OtpExpiradoException.
    [Fact]
    public void Consumir_DespuesDeCincoMinutos_LanzaOtpExpiradoException()
    {
        // Arrange
        var autorizacion = OtpMother.CrearPendiente();
        var vencido = new DateTimeOffset(2026, 12, 20, 14, 5, 1, TimeSpan.Zero);

        // Act
        var accion = () => autorizacion.Consumir(
            OtpMother.ReciboId,
            OtpMother.ClaveIdempotenciaDefecto,
            vencido,
            UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<OtpExpiradoException>()
            .Where(ex => ex.EstadoHttp == 410 && ex.Codigo == OtpExpiradoException.CodigoError);
    }

    // RN-PLT-03: Consumir una autorización ya consumida lanza OtpYaConsumidoException (409).
    [Fact]
    public void Consumir_CuandoYaEstaConsumida_LanzaOtpYaConsumidoException()
    {
        // Arrange
        var autorizacion = OtpMother.CrearConsumida();

        // Act
        var accion = () => autorizacion.Consumir(
            Guid.Parse("01950000-0000-7000-8000-000000009998"),
            "otra-clave",
            OtpMother.FechaBaseUtc.AddMinutes(2),
            UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<OtpYaConsumidoException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == OtpYaConsumidoException.CodigoError);
    }

    // RN-PLT-03: Consumir una autorización bloqueada lanza OtpBloqueadoException (403).
    [Fact]
    public void Consumir_CuandoEstaBloqueada_LanzaOtpBloqueadoException()
    {
        // Arrange
        var autorizacion = OtpMother.CrearBloqueada();

        // Act
        var accion = () => autorizacion.Consumir(
            OtpMother.ReciboId,
            OtpMother.ClaveIdempotenciaDefecto,
            OtpMother.FechaBaseUtc.AddMinutes(2),
            UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<OtpBloqueadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == OtpBloqueadoException.CodigoError);
    }

    // RN-PLT-03: MarcarExpirada transiciona PENDIENTE -> EXPIRADA y es idempotente si ya expiró.
    [Fact]
    public void MarcarExpirada_EnPendienteYRepetida_EsIdempotente()
    {
        // Arrange
        var autorizacion = OtpMother.CrearPendiente();
        var instante = OtpMother.FechaBaseUtc.AddMinutes(6);

        // Act
        autorizacion.MarcarExpirada(instante, UsuarioSistema.Id);
        var versionTrasExpirar = autorizacion.Version;
        autorizacion.MarcarExpirada(instante.AddMinutes(1), UsuarioSistema.Id);

        // Assert
        autorizacion.Estado.Should().Be(EstadoOtp.Expirada);
        autorizacion.Version.Should().Be(versionTrasExpirar);
    }

    // RN-PLT-03: Los enums OTP convierten bidireccionalmente sus códigos en MAYÚSCULAS y rechazan valores ajenos.
    [Theory]
    [InlineData("CONFIRMAR_DESEMBOLSO", TipoOperacionOtp.ConfirmarDesembolso)]
    [InlineData("revocar_beca", TipoOperacionOtp.RevocarBeca)]
    [InlineData(" MODIFICAR_DATOS_PAGO ", TipoOperacionOtp.ModificarDatosPago)]
    public void TipoOperacionOtp_DesdeCodigoYACodigo_ConvierteCorrectamente(
        string codigoEntrada,
        TipoOperacionOtp esperado)
    {
        // Act
        var parseado = TipoOperacionOtpExtensions.DesdeCodigo(codigoEntrada);

        // Assert
        parseado.Should().Be(esperado);
        parseado.ACodigo().Should().Be(codigoEntrada.Trim().ToUpperInvariant());
    }

    // RN-PLT-03: EventoSeguridadOtpRegistrado preserva metadatos de trazabilidad sin incluir código ni hash.
    [Fact]
    public void EventoSeguridadOtpRegistrado_ConDatosValidos_NormalizaMetadatosDeSeguridad()
    {
        // Arrange
        var otpId = Guid.Parse("01950000-0000-7000-8000-000000009701");
        var correlationId = Guid.Parse("01950000-0000-7000-8000-000000009702");
        var bloqueadoHasta = OtpMother.FechaBaseUtc.AddMinutes(15);

        // Act
        var evento = new EventoSeguridadOtpRegistrado(
            otpId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.RevocarBeca,
            " beca ",
            OtpMother.RecursoId,
            EventoSeguridadOtpRegistrado.MotivoBloqueadoIntentosFallidos,
            intentosFallidos: 3,
            bloqueadoHasta,
            " 10.1.2.3 ",
            versionAgregado: 4,
            correlationId,
            OtpMother.FechaBaseUtc);

        // Assert
        evento.AutorizacionOtpId.Should().Be(otpId);
        evento.CorrelationId.Should().Be(correlationId);
        evento.RecursoTipo.Should().Be("BECA");
        evento.MotivoEvento.Should().Be("OTP_BLOQUEADO_INTENTOS_FALLIDOS");
        evento.IntentosFallidos.Should().Be(3);
        evento.BloqueadoHastaUtc.Should().Be(bloqueadoHasta);
        evento.IpSolicitud.Should().Be("10.1.2.3");
        evento.VersionAgregado.Should().Be(4);
    }
}
