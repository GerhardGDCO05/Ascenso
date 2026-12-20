using Ascenso.Postulaciones.Application.Rubricas.Comandos.AgregarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EditarCriterio;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.1): Validadores AgregarCriterioCommandValidator y EditarCriterioCommandValidator — bordes, decimales y VALIDACION_FALLIDA.
public sealed class CriteriosCommandValidatorTests
{
    private static AgregarCriterioCommandValidator CrearSutAgregar() => new();

    private static EditarCriterioCommandValidator CrearSutEditar() => new();

    // HU 7.1 (RF-07): Agregar criterio con valores límite válidos (peso 0.01/100.00 y puntaje 0.00..1000.00) pasa validación.
    [Theory]
    [InlineData(0.01, 0.00, 0.01)]
    [InlineData(100.00, 0.00, 1000.00)]
    [InlineData(30.50, 999.99, 1000.00)]
    public void ValidarAgregar_ConValoresLimiteValidos_EsValido(
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(
            UuidV7.Nuevo(),
            new string('N', CriterioEvaluacion.LongitudMaximaNombre),
            new string('D', CriterioEvaluacion.LongitudMaximaDescripcion),
            pesoPorcentual,
            puntajeMinimo,
            puntajeMaximo);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 7.1 (RF-07): RubricaId vacío al agregar criterio falla con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarAgregar_ConRubricaIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(Guid.Empty, "Nombre", "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(AgregarCriterioCommand.RubricaId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Nombre vacío, solo espacios o mayor a 200 caracteres falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarAgregar_ConNombreVacioOEspacios_FallaConValidacionFallida(string nombreInvalido)
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(UuidV7.Nuevo(), nombreInvalido, "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e =>
            e.PropertyName == nameof(AgregarCriterioCommand.Nombre)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Nombre mayor a 200 caracteres y descripción mayor a 1000 caracteres fallan con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarAgregar_ConNombreYDescripcionExcedidos_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(
            UuidV7.Nuevo(),
            new string('N', CriterioEvaluacion.LongitudMaximaNombre + 1),
            new string('D', CriterioEvaluacion.LongitudMaximaDescripcion + 1),
            50.00m,
            0.00m,
            20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(AgregarCriterioCommand.Nombre));
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(AgregarCriterioCommand.Descripcion));
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Descripción vacía o solo espacios falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarAgregar_ConDescripcionVaciaOEspacios_FallaConValidacionFallida(string descripcionInvalida)
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(UuidV7.Nuevo(), "Nombre válido", descripcionInvalida, 50.00m, 0.00m, 20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e =>
            e.PropertyName == nameof(AgregarCriterioCommand.Descripcion)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Peso cero, negativo, mayor a 100.00 o con más de 2 decimales falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(0.00)]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    [InlineData(33.333)]
    public void ValidarAgregar_ConPesoInvalido_FallaConValidacionFallida(decimal pesoInvalido)
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(UuidV7.Nuevo(), "Nombre", "Descripción", pesoInvalido, 0.00m, 20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e =>
            e.PropertyName == nameof(AgregarCriterioCommand.PesoPorcentual)
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Puntajes fuera de [0.00, 1000.00], con >2 decimales o mínimo >= máximo fallan con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(-0.01, 20.00)]
    [InlineData(1000.01, 1000.02)]
    [InlineData(0.123, 20.00)]
    [InlineData(0.00, -0.01)]
    [InlineData(0.00, 1000.01)]
    [InlineData(0.00, 20.123)]
    [InlineData(10.00, 10.00)]
    [InlineData(15.00, 10.00)]
    public void ValidarAgregar_ConRangoPuntajeInvalido_FallaConValidacionFallida(
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Arrange
        var sut = CrearSutAgregar();
        var comando = new AgregarCriterioCommand(
            UuidV7.Nuevo(),
            "Nombre",
            "Descripción",
            50.00m,
            puntajeMinimo,
            puntajeMaximo);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Editar criterio con identificadores y datos válidos pasa validación.
    [Fact]
    public void ValidarEditar_ConDatosValidos_EsValido()
    {
        // Arrange
        var sut = CrearSutEditar();
        var comando = new EditarCriterioCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Mérito Académico",
            "Promedio ponderado verificado.",
            60.00m,
            0.00m,
            100.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 7.1 (RF-07): RubricaId o CriterioId vacíos al editar criterio fallan con VALIDACION_FALLIDA.
    [Theory]
    [MemberData(nameof(IdentificadoresInvalidosEditar))]
    public void ValidarEditar_ConIdentificadoresVacios_FallaConValidacionFallida(
        Guid rubricaId,
        Guid criterioId,
        string propiedadEsperada)
    {
        // Arrange
        var sut = CrearSutEditar();
        var comando = new EditarCriterioCommand(
            rubricaId,
            criterioId,
            "Nombre",
            "Descripción",
            50.00m,
            0.00m,
            20.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == propiedadEsperada
            && e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 7.1 (RF-07): Editar criterio con peso y rango inválidos aplica todas las reglas compartidas con código VALIDACION_FALLIDA.
    [Fact]
    public void ValidarEditar_ConDatosDeCriterioInvalidos_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearSutEditar();
        var comando = new EditarCriterioCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            string.Empty,
            string.Empty,
            100.01m,
            20.00m,
            10.00m);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(EditarCriterioCommand.Nombre));
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(EditarCriterioCommand.Descripcion));
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(EditarCriterioCommand.PesoPorcentual));
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(EditarCriterioCommand.PuntajeMaximo));
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
    }

    public static TheoryData<Guid, Guid, string> IdentificadoresInvalidosEditar()
        => new()
        {
            { Guid.Empty, UuidV7.Nuevo(), nameof(EditarCriterioCommand.RubricaId) },
            { UuidV7.Nuevo(), Guid.Empty, nameof(EditarCriterioCommand.CriterioId) }
        };
}
