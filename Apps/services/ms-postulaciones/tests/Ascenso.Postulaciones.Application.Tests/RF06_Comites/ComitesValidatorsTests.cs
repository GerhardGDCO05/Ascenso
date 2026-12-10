using Ascenso.Postulaciones.Application.Comites.Comandos.AgregarMiembroComite;
using Ascenso.Postulaciones.Application.Comites.Comandos.CrearComiteEvaluador;
using Ascenso.Postulaciones.Application.Comites.Comandos.DesvincularMiembroComite;
using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComiteEvaluador;
using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComitePorPrograma;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.1): Validadores FluentValidation de comandos y consultas de comités evaluadores con código contractual VALIDACION_FALLIDA.
public sealed class ComitesValidatorsTests
{
    private static CrearComiteEvaluadorCommandValidator CrearValidadorCrear() => new();

    private static AgregarMiembroComiteCommandValidator CrearValidadorAgregarMiembro() => new();

    private static DesvincularMiembroComiteCommandValidator CrearValidadorDesvincular() => new();

    private static ObtenerComiteEvaluadorQueryValidator CrearValidadorObtenerPorId() => new();

    private static ObtenerComitePorProgramaQueryValidator CrearValidadorObtenerPorPrograma() => new();

    // HU 6.1 (RF-06): CrearComiteEvaluadorCommandValidator acepta comandos válidos, incluido el límite de 200 caracteres.
    [Fact]
    public void ValidarCrearComite_ConDatosValidosYNombreEnLimite200_EsValido()
    {
        // Arrange
        var sut = CrearValidadorCrear();
        var comando = new CrearComiteEvaluadorCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            new string('A', ComiteEvaluador.LongitudMaximaNombre),
            UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.1 (RF-06): CrearComiteEvaluadorCommandValidator rechaza identificadores vacíos o nombres vacíos/excedidos con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false, false, "Comité válido")]
    [InlineData(false, true, false, "Comité válido")]
    [InlineData(false, false, true, "Comité válido")]
    [InlineData(false, false, false, "")]
    [InlineData(false, false, false, "   ")]
    public void ValidarCrearComite_ConCamposObligatoriosInvalidos_FallaConValidacionFallida(
        bool programaVacio,
        bool convocatoriaVacia,
        bool jefaturaVacia,
        string nombre)
    {
        // Arrange
        var sut = CrearValidadorCrear();
        var comando = new CrearComiteEvaluadorCommand(
            programaVacio ? Guid.Empty : UuidV7.Nuevo(),
            convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo(),
            nombre,
            jefaturaVacia ? Guid.Empty : UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.1 (RF-06): CrearComiteEvaluadorCommandValidator rechaza nombres con más de 200 caracteres con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarCrearComite_ConNombreMayorA200Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearValidadorCrear();
        var comando = new CrearComiteEvaluadorCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            new string('A', ComiteEvaluador.LongitudMaximaNombre + 1),
            UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(error =>
            error.PropertyName == nameof(CrearComiteEvaluadorCommand.Nombre)
            && error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.1 (RF-06): AgregarMiembroComiteCommandValidator acepta tipos INTERNO y EXTERNO sin sensibilidad a mayúsculas/espacios.
    [Theory]
    [InlineData("INTERNO")]
    [InlineData("EXTERNO")]
    [InlineData("  interno  ")]
    public void ValidarAgregarMiembro_ConDatosYTipoValidos_EsValido(string tipo)
    {
        // Arrange
        var sut = CrearValidadorAgregarMiembro();
        var comando = new AgregarMiembroComiteCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), tipo);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.1 (RF-06): AgregarMiembroComiteCommandValidator rechaza IDs vacíos o tipo vacío/fuera de catálogo con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false, "INTERNO")]
    [InlineData(false, true, "INTERNO")]
    [InlineData(false, false, "")]
    [InlineData(false, false, "   ")]
    [InlineData(false, false, "INVITADO")]
    public void ValidarAgregarMiembro_ConDatosOTipoInvalidos_FallaConValidacionFallida(
        bool comiteVacio,
        bool usuarioVacio,
        string tipo)
    {
        // Arrange
        var sut = CrearValidadorAgregarMiembro();
        var comando = new AgregarMiembroComiteCommand(
            comiteVacio ? Guid.Empty : UuidV7.Nuevo(),
            usuarioVacio ? Guid.Empty : UuidV7.Nuevo(),
            tipo);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.1 (RF-06): DesvincularMiembroComiteCommandValidator acepta identificadores válidos.
    [Fact]
    public void ValidarDesvincularMiembro_ConIdentificadoresValidos_EsValido()
    {
        // Arrange
        var sut = CrearValidadorDesvincular();
        var comando = new DesvincularMiembroComiteCommand(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.1 (RF-06): DesvincularMiembroComiteCommandValidator rechaza identificadores vacíos con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ValidarDesvincularMiembro_ConIdentificadorVacio_FallaConValidacionFallida(
        bool comiteVacio,
        bool miembroVacio)
    {
        // Arrange
        var sut = CrearValidadorDesvincular();
        var comando = new DesvincularMiembroComiteCommand(
            comiteVacio ? Guid.Empty : UuidV7.Nuevo(),
            miembroVacio ? Guid.Empty : UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.1 (RF-06): ObtenerComiteEvaluadorQueryValidator acepta ComiteId válido y rechaza Guid.Empty con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarObtenerComitePorId_ConComiteIdValido_EsValido()
    {
        // Arrange
        var sut = CrearValidadorObtenerPorId();
        var query = new ObtenerComiteEvaluadorQuery(UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.1 (RF-06): ObtenerComiteEvaluadorQueryValidator rechaza ComiteId vacío con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarObtenerComitePorId_ConComiteIdVacio_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearValidadorObtenerPorId();
        var query = new ObtenerComiteEvaluadorQuery(Guid.Empty);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.1 (RF-06): ObtenerComitePorProgramaQueryValidator acepta programa y convocatoria válidos.
    [Fact]
    public void ValidarObtenerComitePorPrograma_ConIdentificadoresValidos_EsValido()
    {
        // Arrange
        var sut = CrearValidadorObtenerPorPrograma();
        var query = new ObtenerComitePorProgramaQuery(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.1 (RF-06): ObtenerComitePorProgramaQueryValidator rechaza identificadores vacíos con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ValidarObtenerComitePorPrograma_ConIdentificadorVacio_FallaConValidacionFallida(
        bool programaVacio,
        bool convocatoriaVacia)
    {
        // Arrange
        var sut = CrearValidadorObtenerPorPrograma();
        var query = new ObtenerComitePorProgramaQuery(
            programaVacio ? Guid.Empty : UuidV7.Nuevo(),
            convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo());

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }
}
