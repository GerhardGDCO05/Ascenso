using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using FluentAssertions;

namespace Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp;

// RN-PLT-03: Generación criptográfica de 6 dígitos, hashing salteado PBKDF2-SHA256 y verificación en tiempo constante.
public sealed class ProveedorCodigoOtpCriptograficoTests
{
    // RN-PLT-03: GenerarCodigoNumerico emite un código numérico exacto de 6 dígitos con ceros a la izquierda preservados.
    [Fact]
    public void GenerarCodigoNumerico_InvocadoMultiplesVeces_SiempreRetornaSeisDigitosNumericos()
    {
        // Arrange
        var sut = new ProveedorCodigoOtpCriptografico();

        // Act
        var codigos = Enumerable.Range(0, 25)
            .Select(_ => sut.GenerarCodigoNumerico())
            .ToArray();

        // Assert
        codigos.Should().AllSatisfy(codigo => codigo.Should().MatchRegex(@"^\d{6}$"));
    }

    // RN-PLT-03: CalcularHash usa salt aleatorio único por emisión (PBKDF2-SHA256 >= 100k iteraciones) y nunca expone el código plano.
    [Fact]
    public void CalcularHashYVerificarCodigo_MismoCodigo_ProduceHashesDistintosYVerificaEnTiempoConstante()
    {
        // Arrange
        var sut = new ProveedorCodigoOtpCriptografico();
        const string codigo = "048291";

        // Act
        var hash1 = sut.CalcularHash(codigo);
        var hash2 = sut.CalcularHash(codigo);

        // Assert
        hash1.Should().StartWith("v1$100000$");
        hash1.Should().NotBe(hash2);
        hash1.Should().NotContain(codigo);
        sut.VerificarCodigo(codigo, hash1).Should().BeTrue();
        sut.VerificarCodigo(codigo, hash2).Should().BeTrue();
        sut.VerificarCodigo("048292", hash1).Should().BeFalse();
        sut.VerificarCodigo(codigo, "v1$1000$invalido$invalido").Should().BeFalse();
        sut.VerificarCodigo(codigo, "formato-corrupto").Should().BeFalse();
    }
}
