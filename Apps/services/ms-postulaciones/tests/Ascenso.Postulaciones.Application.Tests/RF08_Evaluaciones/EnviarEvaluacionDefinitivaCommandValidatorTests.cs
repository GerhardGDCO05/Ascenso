using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.EnviarEvaluacionDefinitiva;
using Ascenso.Postulaciones.Domain.Comun;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Validador FluentValidation EnviarEvaluacionDefinitivaCommandValidator — código VALIDACION_FALLIDA.
public sealed class EnviarEvaluacionDefinitivaCommandValidatorTests
{
    private static EnviarEvaluacionDefinitivaCommandValidator CrearSut() => new();

    // HU 8.1 (RF-08): Un identificador de asignación no vacío pasa la validación.
    [Fact]
    public void Validar_ConAsignacionIdValido_EsValido()
    {
        // Arrange
        var sut = CrearSut();

        // Act
        var resultado = sut.Validate(new EnviarEvaluacionDefinitivaCommand(UuidV7.Nuevo()));

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 8.1 (RF-08): Un identificador de asignación vacío falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConAsignacionIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();

        // Act
        var resultado = sut.Validate(new EnviarEvaluacionDefinitivaCommand(Guid.Empty));

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(EnviarEvaluacionDefinitivaCommand.AsignacionEvaluacionId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }
}
