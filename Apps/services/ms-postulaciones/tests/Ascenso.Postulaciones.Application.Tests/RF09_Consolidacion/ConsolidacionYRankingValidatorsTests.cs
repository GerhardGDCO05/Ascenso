using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.RevisarDiscrepanciaConsolidacion;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ListarResultadosConsolidadosConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerResultadoConsolidadoPostulacion;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1 / HU 9.2): Validadores FluentValidation de comandos y consultas de consolidación y ranking — bordes y códigos contractuales.
public sealed class ConsolidacionYRankingValidatorsTests
{
    // HU 9.1 (RF-09): ObtenerResultadoConsolidadoPostulacionQueryValidator emite VALIDACION_FALLIDA ante PostulacionId vacío.
    [Fact]
    public void ObtenerResultadoConsolidadoValidator_ConPostulacionIdVacio_RetornaCodigoValidacionFallida()
    {
        // Arrange
        var sut = new ObtenerResultadoConsolidadoPostulacionQueryValidator();

        // Act
        var resultado = sut.Validate(new ObtenerResultadoConsolidadoPostulacionQuery(Guid.Empty));

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 9.1 (RF-09): ListarResultadosConsolidadosConvocatoriaQueryValidator emite VALIDACION_FALLIDA en todos los bordes inválidos.
    [Theory]
    [InlineData(true, 1, 20)]
    [InlineData(false, 0, 20)]
    [InlineData(false, 1, 0)]
    [InlineData(false, 1, 101)]
    public void ListarResultadosConsolidadosValidator_ConEntradasInvalidas_RetornaCodigoValidacionFallida(
        bool convocatoriaVacia,
        int pagina,
        int tamano)
    {
        // Arrange
        var sut = new ListarResultadosConsolidadosConvocatoriaQueryValidator();
        var query = new ListarResultadosConsolidadosConvocatoriaQuery(
            convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo(),
            Pagina: pagina,
            Tamano: tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 9.1 (RF-09): ListarResultadosConsolidadosConvocatoriaQueryValidator acepta bordes exactos de tamaño (1 y 100).
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    public void ListarResultadosConsolidadosValidator_ConPaginacionEnLimitesValidos_EsValido(int pagina, int tamano)
    {
        // Arrange
        var sut = new ListarResultadosConsolidadosConvocatoriaQueryValidator();
        var query = new ListarResultadosConsolidadosConvocatoriaQuery(UuidV7.Nuevo(), Pagina: pagina, Tamano: tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 9.1 (RF-09): ConsolidarPostulacionCommandValidator valida PostulacionId y emite CONSOLIDACION_INVALIDA.
    [Fact]
    public void ConsolidarPostulacionValidator_ConPostulacionIdVacio_RetornaConsolidacionInvalida()
    {
        // Arrange
        var sut = new ConsolidarPostulacionCommandValidator();

        // Act
        var resultado = sut.Validate(new ConsolidarPostulacionCommand(Guid.Empty));

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == ConsolidacionInvalidaException.CodigoError);
    }

    // HU 9.1 (RF-09): RevisarDiscrepanciaConsolidacionCommandValidator acepta exactamente 10 y 1000 caracteres útiles (tras trim).
    [Theory]
    [InlineData(10)]
    [InlineData(1000)]
    public void RevisarDiscrepanciaValidator_ConComentarioEnLimitesExactos_EsValido(int longitud)
    {
        // Arrange
        var sut = new RevisarDiscrepanciaConsolidacionCommandValidator();
        var comando = new RevisarDiscrepanciaConsolidacionCommand(
            UuidV7.Nuevo(),
            $"  {new string('C', longitud)}  ");

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 9.1 (RF-09): RevisarDiscrepanciaConsolidacionCommandValidator emite COMENTARIO_REVISION_REQUERIDO en comentarios nulos, vacíos, cortos o excedidos.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    [InlineData("   123456789   ")]
    public void RevisarDiscrepanciaValidator_ConComentarioInvalido_RetornaCodigoContractual(string comentario)
    {
        // Arrange
        var sut = new RevisarDiscrepanciaConsolidacionCommandValidator();
        var comando = new RevisarDiscrepanciaConsolidacionCommand(UuidV7.Nuevo(), comentario);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(
            e => e.ErrorCode == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError);
    }

    // HU 9.1 (RF-09): RevisarDiscrepanciaConsolidacionCommandValidator rechaza comentario de 1001 caracteres con COMENTARIO_REVISION_REQUERIDO.
    [Fact]
    public void RevisarDiscrepanciaValidator_ConComentarioExcedido_RetornaCodigoContractual()
    {
        // Arrange
        var sut = new RevisarDiscrepanciaConsolidacionCommandValidator();
        var comando = new RevisarDiscrepanciaConsolidacionCommand(
            UuidV7.Nuevo(),
            new string('X', ResultadoConsolidadoRanking.LongitudMaximaComentarioRevision + 1));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(
            e => e.ErrorCode == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError);
    }

    // HU 9.2 (RF-09): ObtenerRankingConvocatoriaQueryValidator acepta clasificaciones válidas (o vacías) y bordes de paginación.
    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData("", 1, 20)]
    [InlineData("DENTRO_DE_CUPO", 1, 100)]
    [InlineData("lista_de_espera", 2, 50)]
    public void ObtenerRankingValidator_ConParametrosValidos_EsValido(string? clasificacion, int pagina, int tamano)
    {
        // Arrange
        var sut = new ObtenerRankingConvocatoriaQueryValidator();
        var query = new ObtenerRankingConvocatoriaQuery(UuidV7.Nuevo(), clasificacion, pagina, tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 9.2 (RF-09): ObtenerRankingConvocatoriaQueryValidator rechaza entradas inválidas con RANKING_INVALIDO.
    [Theory]
    [InlineData(true, null, 1, 20)]
    [InlineData(false, null, 0, 20)]
    [InlineData(false, null, 1, 0)]
    [InlineData(false, null, 1, 101)]
    [InlineData(false, "NO_EXISTE", 1, 20)]
    public void ObtenerRankingValidator_ConParametrosInvalidos_RetornaRankingInvalido(
        bool convocatoriaVacia,
        string? clasificacion,
        int pagina,
        int tamano)
    {
        // Arrange
        var sut = new ObtenerRankingConvocatoriaQueryValidator();
        var query = new ObtenerRankingConvocatoriaQuery(
            convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo(),
            clasificacion,
            pagina,
            tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
    }

    // HU 9.2 (RF-09): ConfirmarRankingConvocatoriaCommandValidator y ConsultarAdjudicabilidadPostulacionQueryValidator rechazan Guid.Empty con RANKING_INVALIDO.
    [Fact]
    public void ConfirmarYAdjudicabilidadValidators_ConIdentificadoresVacios_RetornanRankingInvalido()
    {
        // Arrange
        var confirmarSut = new ConfirmarRankingConvocatoriaCommandValidator();
        var adjudicabilidadSut = new ConsultarAdjudicabilidadPostulacionQueryValidator();

        // Act
        var resConfirmar = confirmarSut.Validate(new ConfirmarRankingConvocatoriaCommand(Guid.Empty));
        var resAdjudicabilidad = adjudicabilidadSut.Validate(new ConsultarAdjudicabilidadPostulacionQuery(Guid.Empty));

        // Assert
        resConfirmar.IsValid.Should().BeFalse();
        resConfirmar.Errors.Should().ContainSingle(e => e.ErrorCode == RankingInvalidoException.CodigoError);
        resAdjudicabilidad.IsValid.Should().BeFalse();
        resAdjudicabilidad.Errors.Should().ContainSingle(e => e.ErrorCode == RankingInvalidoException.CodigoError);
    }
}
