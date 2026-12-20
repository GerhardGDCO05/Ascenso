using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.GuardarBorradorEvaluacion;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Validador FluentValidation GuardarBorradorEvaluacionCommandValidator — código contractual EVALUACION_INVALIDA.
public sealed class GuardarBorradorEvaluacionCommandValidatorTests
{
    private static GuardarBorradorEvaluacionCommandValidator CrearSut() => new();

    // HU 8.1 (RF-08): Un comando con asignación, calificaciones dentro de límites y comentarios válidos pasa validación.
    [Fact]
    public void Validar_ConDatosValidosEnLimitesTecnicos_EsValido()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new GuardarBorradorEvaluacionCommand(
            UuidV7.Nuevo(),
            [
                new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 0.00m, "Comentario válido"),
                new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 1000.00m, null)
            ],
            "Comentarios generales");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 8.1 (RF-08): Asignación vacía falla con código contractual EVALUACION_INVALIDA.
    [Fact]
    public void Validar_ConAsignacionIdVacio_FallaConEvaluacionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new GuardarBorradorEvaluacionCommand(
            Guid.Empty,
            [new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 10.00m, null)]);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(GuardarBorradorEvaluacionCommand.AsignacionEvaluacionId)
            && e.ErrorCode == "EVALUACION_INVALIDA");
    }

    // HU 8.1 (RF-08): Lista de calificaciones vacía o nula falla con EVALUACION_INVALIDA.
    [Fact]
    public void Validar_ConCalificacionesVacias_FallaConEvaluacionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new GuardarBorradorEvaluacionCommand(UuidV7.Nuevo(), []);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
    }

    // HU 8.1 (RF-08): Colección de calificaciones nula o con elemento nulo falla con EVALUACION_INVALIDA.
    [Fact]
    public void Validar_ConCalificacionesNulaOElementoNulo_FallaConEvaluacionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var comandoNulo = new GuardarBorradorEvaluacionCommand(UuidV7.Nuevo(), null!);
        var comandoElementoNulo = new GuardarBorradorEvaluacionCommand(
            UuidV7.Nuevo(),
            [null!]);

        // Act
        var resultadoNulo = sut.Validate(comandoNulo);
        var resultadoElementoNulo = sut.Validate(comandoElementoNulo);

        // Assert
        resultadoNulo.IsValid.Should().BeFalse();
        resultadoNulo.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
        resultadoElementoNulo.IsValid.Should().BeFalse();
        resultadoElementoNulo.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
    }

    // HU 8.1 (RF-08): Criterios duplicados en la solicitud fallan con EVALUACION_INVALIDA.
    [Fact]
    public void Validar_ConCriteriosDuplicados_FallaConEvaluacionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var criterioId = UuidV7.Nuevo();
        var comando = new GuardarBorradorEvaluacionCommand(
            UuidV7.Nuevo(),
            [
                new DatosCalificacionCriterioCommand(criterioId, 10.00m, null),
                new DatosCalificacionCriterioCommand(criterioId, 12.00m, null)
            ]);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
    }

    // HU 8.1 (RF-08): Puntaje fuera de rango técnico [0, 1000] o con más de 2 decimales falla con EVALUACION_INVALIDA.
    [Theory]
    [InlineData(-0.01)]
    [InlineData(1000.01)]
    [InlineData(10.123)]
    public void Validar_ConPuntajeInvalidoOExcesoDeDecimales_FallaConEvaluacionInvalida(decimal puntajeInvalido)
    {
        // Arrange
        var sut = CrearSut();
        var comando = new GuardarBorradorEvaluacionCommand(
            UuidV7.Nuevo(),
            [new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), puntajeInvalido, null)]);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
    }

    // HU 8.1 (RF-08): Criterio vacío y comentarios excedidos reportan todas las reglas con EVALUACION_INVALIDA.
    [Fact]
    public void Validar_ConCriterioVacioYComentariosExcedidos_FallaConEvaluacionInvalidaEnTodasLasReglas()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new GuardarBorradorEvaluacionCommand(
            UuidV7.Nuevo(),
            [
                new DatosCalificacionCriterioCommand(
                    Guid.Empty,
                    10.00m,
                    new string('a', DatosCalificacionCriterio.LongitudMaximaComentario + 1))
            ],
            new string('b', Evaluacion.LongitudMaximaComentariosGenerales + 1));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().HaveCountGreaterThanOrEqualTo(3);
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
    }
}
