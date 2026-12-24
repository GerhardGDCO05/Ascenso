using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Servicios;
using Ascenso.Plataforma.Domain.Tests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF_SeguridadOtp;

// RN-PLT-03: Servicio de dominio CalculadorHuellaVinculacionOtp (normalización canónica SHA-256).
public sealed class CalculadorHuellaVinculacionOtpTests
{
    private static readonly Guid _autorizacionId = Guid.Parse("01950000-0000-7000-8000-000000009501");

    // RN-PLT-03: Normaliza recursoTipo y huellaPayload (Trim + UpperInvariant) generando la misma huella SHA-256.
    [Fact]
    public void Calcular_ConEspaciosYMinusculasEnRecursoYPayload_GeneraMismaHuellaCanonica()
    {
        // Arrange
        const string recursoOriginal = "  beca  ";
        const string payloadOriginal = "  a1b2c3d4e5f6  ";

        // Act
        var huellaNormalizada = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            "BECA",
            OtpMother.RecursoId,
            "A1B2C3D4E5F6");

        var huellaSinNormalizar = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            recursoOriginal,
            OtpMother.RecursoId,
            payloadOriginal);

        // Assert
        huellaSinNormalizar.Should().Be(huellaNormalizada);
        huellaNormalizada.Should().HaveLength(64);
        huellaNormalizada.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    // RN-PLT-03: Cualquier cambio en la tupla vinculada produce una huella criptográfica diferente.
    [Fact]
    public void Calcular_CuandoCambiaAlgunCampoDeLaTupla_ProduceHuellasDistintas()
    {
        // Arrange
        var huellaBase = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            OtpMother.RecursoTipoDefecto,
            OtpMother.RecursoId,
            OtpMother.HuellaPayloadDefecto);

        // Act
        var otraOperacion = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.RevocarBeca,
            OtpMother.RecursoTipoDefecto,
            OtpMother.RecursoId,
            OtpMother.HuellaPayloadDefecto);

        var otroUsuario = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            Guid.Parse("01950000-0000-7000-8000-000000009999"),
            TipoOperacionOtp.ConfirmarDesembolso,
            OtpMother.RecursoTipoDefecto,
            OtpMother.RecursoId,
            OtpMother.HuellaPayloadDefecto);

        var otroPayload = CalculadorHuellaVinculacionOtp.Calcular(
            _autorizacionId,
            OtpMother.UsuarioId,
            TipoOperacionOtp.ConfirmarDesembolso,
            OtpMother.RecursoTipoDefecto,
            OtpMother.RecursoId,
            "OTRA_HUELLA_DISTINTA");

        // Assert
        otraOperacion.Should().NotBe(huellaBase);
        otroUsuario.Should().NotBe(huellaBase);
        otroPayload.Should().NotBe(huellaBase);
    }

    // RN-PLT-03: Rechaza identificadores vacíos o campos obligatorios en blanco al calcular la huella.
    [Theory]
    [InlineData(true, false, false, "BECA", "HUELLA")]
    [InlineData(false, true, false, "BECA", "HUELLA")]
    [InlineData(false, false, true, "BECA", "HUELLA")]
    [InlineData(false, false, false, "   ", "HUELLA")]
    [InlineData(false, false, false, "BECA", "")]
    public void Calcular_ConParametrosObligatoriosInvalidos_LanzaArgumentException(
        bool otpVacio,
        bool usuarioVacio,
        bool recursoVacio,
        string recursoTipo,
        string huellaPayload)
    {
        // Arrange
        var otpId = otpVacio ? Guid.Empty : _autorizacionId;
        var usuarioId = usuarioVacio ? Guid.Empty : OtpMother.UsuarioId;
        var recursoId = recursoVacio ? Guid.Empty : OtpMother.RecursoId;

        // Act
        var accion = () => CalculadorHuellaVinculacionOtp.Calcular(
            otpId,
            usuarioId,
            TipoOperacionOtp.ModificarDatosPago,
            recursoTipo,
            recursoId,
            huellaPayload);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }
}
