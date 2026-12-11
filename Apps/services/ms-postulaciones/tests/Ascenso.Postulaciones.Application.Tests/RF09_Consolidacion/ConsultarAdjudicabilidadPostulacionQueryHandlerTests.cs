using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Caso de uso ConsultarAdjudicabilidadPostulacionQueryHandler — compuerta de adjudicabilidad para MS-BEC.
public sealed class ConsultarAdjudicabilidadPostulacionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static ConsultarAdjudicabilidadPostulacionQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IEntradaListaEsperaRepository? listaEsperaRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            listaEsperaRepo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            new ConsultarAdjudicabilidadPostulacionQueryValidator());

    // HU 9.2 (RF-09): PostulacionId vacío falla validación con RANKING_INVALIDO sin invocar repositorios.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConPostulacionIdVacio_LanzaValidacionConCodigoRankingInvalido()
    {
        // Arrange (Dummies de repositorios)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSut(resultadoRepo, listaEsperaRepo);

        // Act
        var accion = () => sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(Guid.Empty));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Resultado CONFIRMADO y DENTRO_DE_CUPO retorna Adjudicable=true sin consultar lista de espera.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConfirmadoDentroDeCupo_RetornaAdjudicableTrueSinConsultarListaEspera()
    {
        // Arrange (Stub resultadoRepo + Dummy listaEsperaRepo)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var fechaConf = _fechaBase.AddHours(2);
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado: 94.00m,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: fechaConf);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, cts.Token).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();

        var sut = CrearSut(resultadoRepo, listaEsperaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), cts.Token);

        // Assert
        dto.PostulacionId.Should().Be(postulacionId);
        dto.ConvocatoriaOrigenId.Should().Be(convocatoriaId);
        dto.Adjudicable.Should().BeTrue();
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.PosicionRanking.Should().Be(1);
        dto.MontoEstimadoBeca.Should().Be(1500.00m);
        dto.FechaConfirmacionRanking.Should().Be(fechaConf);
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Resultado PROVISIONAL retorna Adjudicable=false con motivo RANKING_NO_CONFIRMADO.
    [Fact]
    public async Task ConsultarAdjudicabilidad_EnEstadoProvisional_RetornaNoAdjudicableConMotivoRankingNoConfirmado()
    {
        // Arrange (Stub resultado provisional + Dummy listaEsperaRepo)
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Provisional(postulacionId: postulacionId, puntajeConsolidado: 92.00m);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();

        var sut = CrearSut(resultadoRepo, listaEsperaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        dto.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        dto.Clasificacion.Should().BeNull();
        dto.PosicionRanking.Should().BeNull();
        dto.MontoEstimadoBeca.Should().BeNull();
        dto.FechaConfirmacionRanking.Should().BeNull();
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Resultado CONFIRMADO en LISTA_DE_ESPERA sin promoción retorna Adjudicable=false con FUERA_DE_CUPO_EN_LISTA_DE_ESPERA.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConfirmadoEnListaDeEsperaSinPromocion_RetornaNoAdjudicableFueraDeCupo()
    {
        // Arrange (Stubs resultado confirmado en lista de espera y sin entrada promovida)
        var postulacionId = UuidV7.Nuevo();
        var fechaConf = _fechaBase.AddHours(2);
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            postulacionId: postulacionId,
            puntajeConsolidado: 78.00m,
            posicionRanking: 5,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            fechaConfirmacion: fechaConf);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        listaEsperaRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((EntradaListaEspera?)null);

        var sut = CrearSut(resultadoRepo, listaEsperaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("LISTA_DE_ESPERA");
        dto.PosicionRanking.Should().Be(5);
        dto.MontoEstimadoBeca.Should().Be(1200.00m);
        dto.FechaConfirmacionRanking.Should().Be(fechaConf);
    }

    // HU 9.2 (RF-09): Si no existe resultado consolidado para la postulación lanza ResultadoConsolidadoNoEncontradoException (404).
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoNoExisteResultado_LanzaNoEncontrado()
    {
        // Arrange (Stub devuelve null)
        var postulacionId = UuidV7.Nuevo();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);

        var sut = CrearSut(resultadoRepo: resultadoRepo);

        // Act
        var accion = () => sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<ResultadoConsolidadoNoEncontradoException>()
            .Where(ex => ex.Codigo == "RESULTADO_CONSOLIDADO_NO_ENCONTRADO" && ex.EstadoHttp == 404);
    }
}
