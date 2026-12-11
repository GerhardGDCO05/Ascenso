using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Consulta ConsultarAdjudicabilidadPostulacionQueryHandler para postulaciones en lista de espera y promovidas.
public sealed class ConsultarAdjudicabilidadPromovidaTests
{
    private static readonly DateTimeOffset _fechaPromocion = new(2026, 11, 27, 13, 0, 0, TimeSpan.Zero);

    private static ConsultarAdjudicabilidadPostulacionQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IEntradaListaEsperaRepository? entradaRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            entradaRepo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            new ConsultarAdjudicabilidadPostulacionQueryValidator());

    // HU 10.2 (RF-10): Postulación en LISTA_DE_ESPERA cuya entrada está PROMOVIDA se reporta adjudicable = true.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoListaEsperaFuePromovida_RetornaAdjudicableTrue()
    {
        // Arrange (Stubs de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacionId,
            posicionRanking: 3,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.Promovida(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m,
            fechaPromocion: _fechaPromocion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(entrada);
        var sut = CrearSut(resultadoRepo, entradaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeTrue();
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.PromovidaDeListaEspera.Should().BeTrue();
        dto.EstadoListaEspera.Should().Be("PROMOVIDA");
        dto.PosicionListaEspera.Should().Be(1);
        dto.FechaPromocionListaEspera.Should().Be(_fechaPromocion);
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("LISTA_DE_ESPERA");
        dto.PosicionRanking.Should().Be(3);
        dto.MontoEstimadoBeca.Should().Be(1200.00m);
    }

    // HU 10.2 (RF-10): Postulación en LISTA_DE_ESPERA marcada solo ELEGIBLE_POR_VACANTE sigue no adjudicable.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoSoloElegiblePorVacante_RetornaAdjudicableFalse()
    {
        // Arrange (Stubs de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacionId,
            posicionRanking: 3,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.ElegiblePorVacante(
            convocatoriaId,
            postulacionId: postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(entrada);
        var sut = CrearSut(resultadoRepo, entradaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dto.PromovidaDeListaEspera.Should().BeFalse();
        dto.EstadoListaEspera.Should().Be("ELEGIBLE_POR_VACANTE");
        dto.PosicionListaEspera.Should().Be(1);
        dto.FechaPromocionListaEspera.Should().BeNull();
    }

    // HU 10.2 (RF-10): Postulación DENTRO_DE_CUPO confirmada responde adjudicable sin consultar lista de espera.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoDentroDeCupo_NoConsultaListaEspera()
    {
        // Arrange (Stub de consolidado + Dummy de lista de espera)
        var postulacionId = UuidV7.Nuevo();
        var dentro = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            postulacionId: postulacionId,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(dentro);
        var entradaRepoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSut(resultadoRepo, entradaRepoDummy);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeTrue();
        dto.PromovidaDeListaEspera.Should().BeFalse();
        entradaRepoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 10.2 (RF-10): Postulación en PROVISIONAL responde no adjudicable sin consultar lista de espera.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoProvisional_RetornaNoConfirmadoSinConsultarListaEspera()
    {
        // Arrange (Stub provisional + Dummy de lista de espera)
        var postulacionId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(postulacionId: postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(provisional);
        var entradaRepoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSut(resultadoRepo, entradaRepoDummy);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        entradaRepoDummy.ReceivedCalls().Should().BeEmpty();
    }
}
