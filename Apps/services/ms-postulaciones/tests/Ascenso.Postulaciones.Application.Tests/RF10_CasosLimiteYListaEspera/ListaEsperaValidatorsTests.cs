using Ascenso.Postulaciones.Application.ListaEspera.Comandos.PromoverCandidatoListaEspera;
using Ascenso.Postulaciones.Application.ListaEspera.Comandos.RegistrarVacanteLiberada;
using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerListaEsperaConvocatoria;
using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerSiguienteCandidatoListaEspera;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Validadores FluentValidation de comandos y consultas de Lista de Espera.
public sealed class ListaEsperaValidatorsTests
{
    private static PromoverCandidatoListaEsperaCommandValidator CrearSutPromover() => new();

    private static RegistrarVacanteLiberadaCommandValidator CrearSutVacante() => new();

    private static ObtenerListaEsperaConvocatoriaQueryValidator CrearSutListar() => new();

    private static ObtenerSiguienteCandidatoListaEsperaQueryValidator CrearSutSiguiente() => new();

    // HU 10.2 (RF-10): PromoverCandidatoListaEsperaCommandValidator acepta datos válidos y motivo en el límite exacto.
    [Fact]
    public void ValidarPromover_ConDatosValidos_EsValido()
    {
        // Arrange
        var sut = CrearSutPromover();
        var motivoExacto = new string('M', EntradaListaEspera.LongitudMaximaMotivoPromocion);

        // Act
        var resultado = sut.Validate(new PromoverCandidatoListaEsperaCommand(Guid.NewGuid(), Guid.NewGuid(), motivoExacto));

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 10.2 (RF-10): PromoverCandidatoListaEsperaCommandValidator rechaza convocatoria vacía, entrada vacía o motivo > 500.
    [Fact]
    public void ValidarPromover_ConEntradasInvalidas_FallaConCodigosContractuales()
    {
        // Arrange
        var sut = CrearSutPromover();
        var motivoLargo = new string('M', EntradaListaEspera.LongitudMaximaMotivoPromocion + 1);

        // Act
        var resConv = sut.Validate(new PromoverCandidatoListaEsperaCommand(Guid.Empty));
        var resEntrada = sut.Validate(new PromoverCandidatoListaEsperaCommand(Guid.NewGuid(), Guid.Empty));
        var resMotivo = sut.Validate(new PromoverCandidatoListaEsperaCommand(Guid.NewGuid(), null, motivoLargo));

        // Assert
        resConv.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
        resEntrada.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
        resMotivo.Errors.Should().OnlyContain(e => e.ErrorCode == MotivoPromocionInvalidoException.CodigoError);
    }

    // HU 10.2 (RF-10): RegistrarVacanteLiberadaCommandValidator rechaza convocatoria vacía o motivo > 500 caracteres.
    [Fact]
    public void ValidarRegistrarVacante_ConEntradasInvalidas_FallaConListaEsperaInvalida()
    {
        // Arrange
        var sut = CrearSutVacante();
        var motivoLargo = new string('X', RegistrarVacanteLiberadaCommand.LongitudMaximaMotivoVacante + 1);

        // Act
        var resConv = sut.Validate(new RegistrarVacanteLiberadaCommand(Guid.Empty));
        var resMotivo = sut.Validate(new RegistrarVacanteLiberadaCommand(Guid.NewGuid(), motivoLargo));

        // Assert
        resConv.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
        resMotivo.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
    }

    // HU 10.2 (RF-10): ObtenerListaEsperaConvocatoriaQueryValidator acepta estados válidos y paginación en bordes.
    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData("   ", 1, 20)]
    [InlineData("EN_ESPERA", 1, 100)]
    [InlineData("elegible_por_vacante", 2, 10)]
    [InlineData("PROMOVIDA", 1, 20)]
    public void ValidarObtenerListaEspera_ConParametrosValidos_EsValido(string? estado, int pagina, int tamano)
    {
        // Arrange
        var sut = CrearSutListar();

        // Act
        var resultado = sut.Validate(new ObtenerListaEsperaConvocatoriaQuery(Guid.NewGuid(), estado, pagina, tamano));

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 10.2 (RF-10): ObtenerListaEsperaConvocatoriaQueryValidator rechaza convocatoria vacía, paginación fuera de rango o estado inválido.
    [Theory]
    [InlineData(true, null, 1, 20)]
    [InlineData(false, null, 0, 20)]
    [InlineData(false, null, 1, 0)]
    [InlineData(false, null, 1, 101)]
    [InlineData(false, "EXPIRADA", 1, 20)]
    public void ValidarObtenerListaEspera_ConParametrosInvalidos_FallaConListaEsperaInvalida(
        bool convocatoriaVacia,
        string? estado,
        int pagina,
        int tamano)
    {
        // Arrange
        var sut = CrearSutListar();
        var query = new ObtenerListaEsperaConvocatoriaQuery(
            convocatoriaVacia ? Guid.Empty : Guid.NewGuid(),
            estado,
            pagina,
            tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
    }

    // HU 10.2 (RF-10): ObtenerSiguienteCandidatoListaEsperaQueryValidator rechaza convocatoria vacía.
    [Fact]
    public void ValidarObtenerSiguiente_ConConvocatoriaVacia_FallaConListaEsperaInvalida()
    {
        // Arrange
        var sut = CrearSutSiguiente();

        // Act
        var resultado = sut.Validate(new ObtenerSiguienteCandidatoListaEsperaQuery(Guid.Empty));

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => e.ErrorCode == ListaEsperaInvalidaException.CodigoError);
    }
}
