using Ascenso.Postulaciones.Application.Rubricas.Comandos.CrearRubrica;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.1): Validador CrearRubricaCommandValidator — identificadores requeridos, bordes de nombre y código VALIDACION_FALLIDA.
public sealed class CrearRubricaCommandValidatorTests
{
    private static CrearRubricaCommandValidator CrearSut() => new();

    // HU 7.1 (RF-07): Un comando con identificadores válidos y nombre de exactamente 200 caracteres (tras trim) es válido.
    [Fact]
    public void Validar_ConDatosValidosYNombreEnLongitudMaxima200_EsValido()
    {
        // Arrange
        var sut = CrearSut();
        var nombreLimite = new string('R', RubricaEvaluacion.LongitudMaximaNombre);
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), $"  {nombreLimite}  ");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 7.1 (RF-07): ProgramaBecaId vacío falla con VALIDACION_FALLIDA sobre la propiedad esperada.
    [Fact]
    public void Validar_ConProgramaBecaIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new CrearRubricaCommand(Guid.Empty, UuidV7.Nuevo(), "Rúbrica 2026-II");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(CrearRubricaCommand.ProgramaBecaId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): ConvocatoriaId vacía falla con VALIDACION_FALLIDA sobre la propiedad esperada.
    [Fact]
    public void Validar_ConConvocatoriaIdVacia_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), Guid.Empty, "Rúbrica 2026-II");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(CrearRubricaCommand.ConvocatoriaId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Nombre vacío o compuesto solo de espacios falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validar_ConNombreVacioOEspacios_FallaConValidacionFallida(string nombreInvalido)
    {
        // Arrange
        var sut = CrearSut();
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), nombreInvalido);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e =>
            e.PropertyName == nameof(CrearRubricaCommand.Nombre)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Nombre con 201 caracteres supera el límite permitido y falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConNombreMayorA200Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var nombreExcedido = new string('R', RubricaEvaluacion.LongitudMaximaNombre + 1);
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), nombreExcedido);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(CrearRubricaCommand.Nombre)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }
}
