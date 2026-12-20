using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.3): Validador ClonarRubricaCommandValidator — identificadores obligatorios/opcionales, bordes de nombre y VALIDACION_FALLIDA.
public sealed class ClonarRubricaCommandValidatorTests
{
    private static ClonarRubricaCommandValidator CrearSut() => new();

    // HU 7.3 (RF-07): Un comando con origen y convocatoria destino válidos y sin opcionales pasa validación.
    [Fact]
    public void Validar_ConDatosMinimosSinOpcionales_EsValido()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 7.3 (RF-07): Un comando con programa destino válido y nombre personalizado de 200 caracteres (tras trim) es válido.
    [Fact]
    public void Validar_ConDestinoYNombrePersonalizadoEnLongitudMaxima200_EsValido()
    {
        // Arrange
        var sut = CrearSut();
        var nombreLimite = new string('C', RubricaEvaluacion.LongitudMaximaNombre);
        var comando = new ClonarRubricaCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            $"  {nombreLimite}  ");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 7.3 (RF-07): RubricaOrigenId vacío falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConRubricaOrigenIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ClonarRubricaCommand(Guid.Empty, UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ClonarRubricaCommand.RubricaOrigenId)
            && e.ErrorCode == ClonarRubricaCommandValidator.CodigoErrorValidacion);
    }

    // HU 7.3 (RF-07): ConvocatoriaDestinoId vacía falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConConvocatoriaDestinoIdVacia_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), Guid.Empty);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ClonarRubricaCommand.ConvocatoriaDestinoId)
            && e.ErrorCode == ClonarRubricaCommandValidator.CodigoErrorValidacion);
    }

    // HU 7.3 (RF-07): ProgramaBecaDestinoId presente pero igual a Guid.Empty falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConProgramaBecaDestinoIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), Guid.Empty);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ClonarRubricaCommand.ProgramaBecaDestinoId)
            && e.ErrorCode == ClonarRubricaCommandValidator.CodigoErrorValidacion);
    }

    // HU 7.3 (RF-07): Nombre personalizado presente pero vacío o solo espacios falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validar_ConNombrePersonalizadoVacioOEspacios_FallaConValidacionFallida(string nombreInvalido)
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), Nombre: nombreInvalido);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e =>
            e.PropertyName == nameof(ClonarRubricaCommand.Nombre)
            && e.ErrorCode == ClonarRubricaCommandValidator.CodigoErrorValidacion);
    }

    // HU 7.3 (RF-07): Nombre personalizado con más de 200 caracteres falla con VALIDACION_FALLIDA.
    [Fact]
    public void Validar_ConNombrePersonalizadoMayorA200Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSut();
        var nombreExcedido = new string('C', RubricaEvaluacion.LongitudMaximaNombre + 1);
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), Nombre: nombreExcedido);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ClonarRubricaCommand.Nombre)
            && e.ErrorCode == ClonarRubricaCommandValidator.CodigoErrorValidacion);
    }
}
