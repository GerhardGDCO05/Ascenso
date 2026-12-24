using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp;

// RN-PLT-03: Validadores FluentValidation para emisión y consumo de autorizaciones OTP.
public sealed class ValidadoresOtpTests
{
    // RN-PLT-03: SolicitarOtpCommandValidator acepta operaciones válidas del catálogo permitido.
    [Theory]
    [InlineData("CONFIRMAR_DESEMBOLSO")]
    [InlineData("REVOCAR_BECA")]
    [InlineData("MODIFICAR_DATOS_PAGO")]
    public void SolicitarOtpValidator_ConOperacionPermitidaYCamposValidos_EsValido(string operacion)
    {
        // Arrange
        var sut = new SolicitarOtpCommandValidator();
        var comando = OtpAplicacionMother.CrearComandoSolicitar(operacion: operacion);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // RN-PLT-03: SolicitarOtpCommandValidator rechaza operaciones fuera de catálogo o campos obligatorios vacíos.
    [Theory]
    [InlineData("OPERACION_INVENTADA", "BECA", false, "HUELLA", "OPERACION_OTP_INVALIDA")]
    [InlineData("CONFIRMAR_DESEMBOLSO", "", false, "HUELLA", "RECURSO_TIPO_REQUERIDO")]
    [InlineData("CONFIRMAR_DESEMBOLSO", "BECA", true, "HUELLA", "RECURSO_ID_REQUERIDO")]
    [InlineData("CONFIRMAR_DESEMBOLSO", "BECA", false, "", "HUELLA_PAYLOAD_REQUERIDA")]
    public void SolicitarOtpValidator_ConDatosInvalidos_RechazaConCodigoEsperado(
        string operacion,
        string recursoTipo,
        bool recursoVacio,
        string huellaPayload,
        string codigoEsperado)
    {
        // Arrange
        var sut = new SolicitarOtpCommandValidator();
        var comando = OtpAplicacionMother.CrearComandoSolicitar(
            operacion: operacion,
            recursoTipo: recursoTipo,
            recursoId: recursoVacio ? Guid.Empty : OtpAplicacionMother.RecursoId,
            huellaPayload: huellaPayload);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == codigoEsperado);
    }

    // RN-PLT-03: ConsumirOtpCommandValidator exige encabezados Idempotency-Key y X-Correlation-Id obligatorios.
    [Theory]
    [InlineData("", "corr-123", "CLAVE_IDEMPOTENCIA_REQUERIDA")]
    [InlineData("otp-123", "", "CORRELATION_ID_REQUERIDO")]
    public void ConsumirOtpValidator_SinEncabezadosObligatorios_RechazaConCodigoEsperado(
        string claveIdempotencia,
        string correlationId,
        string codigoEsperado)
    {
        // Arrange
        var sut = new ConsumirOtpCommandValidator();
        var comando = OtpAplicacionMother.CrearComandoConsumir(
            claveIdempotencia: claveIdempotencia,
            correlationId: correlationId);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == codigoEsperado);
    }
}
