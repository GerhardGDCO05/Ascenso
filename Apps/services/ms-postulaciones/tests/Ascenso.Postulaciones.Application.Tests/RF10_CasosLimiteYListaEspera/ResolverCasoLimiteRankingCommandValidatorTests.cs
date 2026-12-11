using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ResolverCasoLimiteRanking;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Validador FluentValidation ResolverCasoLimiteRankingCommandValidator.
public sealed class ResolverCasoLimiteRankingCommandValidatorTests
{
    private const string JustificacionValida = "Priorización por mayor vulnerabilidad socioeconómica acreditada en comité.";

    private static ResolverCasoLimiteRankingCommandValidator CrearSut() => new();

    // HU 10.1 (RF-10): Comando válido con selección única y justificación en rango pasa validación.
    [Fact]
    public void Validar_ConDatosValidos_EsValido()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ResolverCasoLimiteRankingCommand(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            JustificacionValida);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 10.1 (RF-10): Justificación en longitudes exactas de borde (10 y 1000) es válida.
    [Theory]
    [InlineData(10)]
    [InlineData(1000)]
    public void Validar_ConJustificacionEnBordesExactos_EsValido(int longitud)
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ResolverCasoLimiteRankingCommand(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            new string('a', longitud));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 10.1 (RF-10): ConvocatoriaId vacío falla con código RANKING_INVALIDO.
    [Fact]
    public void Validar_ConConvocatoriaVacia_FallaConCodigoRankingInvalido()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ResolverCasoLimiteRankingCommand(Guid.Empty, [Guid.NewGuid()], JustificacionValida);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
    }

    // HU 10.1 (RF-10): Selección nula o vacía falla con código SELECCION_CASO_LIMITE_INVALIDA.
    [Fact]
    public void Validar_ConSeleccionNulaOVacia_FallaConCodigoSeleccionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var comandoNulo = new ResolverCasoLimiteRankingCommand(Guid.NewGuid(), null!, JustificacionValida);
        var comandoVacio = new ResolverCasoLimiteRankingCommand(Guid.NewGuid(), [], JustificacionValida);

        // Act
        var resNulo = sut.Validate(comandoNulo);
        var resVacio = sut.Validate(comandoVacio);

        // Assert
        resNulo.IsValid.Should().BeFalse();
        resNulo.Errors.Should().Contain(e => e.ErrorCode == SeleccionCasoLimiteInvalidaException.CodigoError);
        resVacio.IsValid.Should().BeFalse();
        resVacio.Errors.Should().Contain(e => e.ErrorCode == SeleccionCasoLimiteInvalidaException.CodigoError);
    }

    // HU 10.1 (RF-10): Selección con Guid.Empty o duplicados falla con código SELECCION_CASO_LIMITE_INVALIDA.
    [Fact]
    public void Validar_ConGuidVacioODuplicadoEnSeleccion_FallaConCodigoSeleccionInvalida()
    {
        // Arrange
        var sut = CrearSut();
        var id = Guid.NewGuid();
        var comandoGuidVacio = new ResolverCasoLimiteRankingCommand(Guid.NewGuid(), [Guid.Empty], JustificacionValida);
        var comandoDuplicado = new ResolverCasoLimiteRankingCommand(Guid.NewGuid(), [id, id], JustificacionValida);

        // Act
        var resGuidVacio = sut.Validate(comandoGuidVacio);
        var resDuplicado = sut.Validate(comandoDuplicado);

        // Assert
        resGuidVacio.IsValid.Should().BeFalse();
        resGuidVacio.Errors.Should().Contain(e => e.ErrorCode == SeleccionCasoLimiteInvalidaException.CodigoError);
        resDuplicado.IsValid.Should().BeFalse();
        resDuplicado.Errors.Should().Contain(e => e.ErrorCode == SeleccionCasoLimiteInvalidaException.CodigoError);
    }

    // HU 10.1 (RF-10): Justificación nula, vacía, espacios o menor a 10 caracteres tras Trim falla con JUSTIFICACION_CASO_LIMITE_REQUERIDA.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("   corta   ")]
    public void Validar_ConJustificacionAusenteOCorta_FallaConCodigoJustificacionRequerida(string? justificacion)
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ResolverCasoLimiteRankingCommand(Guid.NewGuid(), [Guid.NewGuid()], justificacion!);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == JustificacionCasoLimiteInvalidaException.CodigoError);
    }

    // HU 10.1 (RF-10): Justificación que supera 1000 caracteres falla con JUSTIFICACION_CASO_LIMITE_REQUERIDA.
    [Fact]
    public void Validar_ConJustificacionMayorA1000Caracteres_FallaConCodigoJustificacionRequerida()
    {
        // Arrange
        var sut = CrearSut();
        var comando = new ResolverCasoLimiteRankingCommand(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            new string('a', ResultadoConsolidadoRanking.LongitudMaximaJustificacionCasoLimite + 1));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == JustificacionCasoLimiteInvalidaException.CodigoError);
    }
}
