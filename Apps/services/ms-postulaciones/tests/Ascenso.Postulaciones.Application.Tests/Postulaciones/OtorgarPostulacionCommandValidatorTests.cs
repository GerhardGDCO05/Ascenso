using Ascenso.Postulaciones.Application.Postulaciones.Comandos.OtorgarPostulacion;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

// RF-15: Validación de entrada de OtorgarPostulacionCommand (PostulacionId e Idempotency-Key).
public sealed class OtorgarPostulacionCommandValidatorTests
{
    private static readonly Guid _postulacionIdValido = Guid.Parse("01900000-0000-7000-8000-000000003001");

    // RF-15: Comando válido con clave dentro del límite (incluyendo borde de 128 chars tras Trim) supera validación.
    [Fact]
    public void Validar_ConPostulacionIdYClaveEnLimite128_EsValido()
    {
        // Arrange
        var sut = new OtorgarPostulacionCommandValidator();
        var clave128 = $"  {new string('a', Postulacion.LongitudMaximaClaveIdempotencia)}  ";
        var comando = new OtorgarPostulacionCommand(_postulacionIdValido, clave128);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // RF-15: PostulacionId vacío falla con código contractual POSTULACION_ID_REQUERIDO.
    [Fact]
    public void Validar_ConPostulacionIdVacio_FallaConPostulacionIdRequerido()
    {
        // Arrange
        var sut = new OtorgarPostulacionCommandValidator();
        var comando = new OtorgarPostulacionCommand(Guid.Empty, "otorgar-oferta-1");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(OtorgarPostulacionCommand.PostulacionId)
            && e.ErrorCode == OtorgarPostulacionCommandValidator.CodigoPostulacionIdRequerido);
    }

    // RF-15: Idempotency-Key nula, vacía o solo espacios falla con IDEMPOTENCY_KEY_REQUERIDA.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Validar_ConIdempotencyKeyAusenteOVacia_FallaConIdempotencyKeyRequerida(string? clave)
    {
        // Arrange
        var sut = new OtorgarPostulacionCommandValidator();
        var comando = new OtorgarPostulacionCommand(_postulacionIdValido, clave);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(OtorgarPostulacionCommand.ClaveIdempotencia)
            && e.ErrorCode == OtorgarPostulacionCommandValidator.CodigoIdempotencyKeyRequerida);
    }

    // RF-15: Idempotency-Key superior a 128 caracteres tras Trim falla con IDEMPOTENCY_KEY_INVALIDA.
    [Fact]
    public void Validar_ConIdempotencyKeyMayorA128Caracteres_FallaConIdempotencyKeyInvalida()
    {
        // Arrange
        var sut = new OtorgarPostulacionCommandValidator();
        var clave129 = new string('z', Postulacion.LongitudMaximaClaveIdempotencia + 1);
        var comando = new OtorgarPostulacionCommand(_postulacionIdValido, clave129);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(OtorgarPostulacionCommand.ClaveIdempotencia)
            && e.ErrorCode == OtorgarPostulacionCommandValidator.CodigoIdempotencyKeyInvalida);
    }
}
