using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.ListaEspera.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Mapeo condicional de ListaEsperaMapeador y adjudicabilidad con entradas de lista de espera.
public sealed class ListaEsperaMapeadorTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    // HU 10.2 (RF-10): AListaEsperaConvocatoriaDto calcula contadores globales, ordena FIFO, filtra por estado y pagina.
    [Fact]
    public void AListaEsperaConvocatoriaDto_ConEntradasDesordenadasYFiltro_CalculaContadoresYPagina()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);

        // Act
        var sinFiltro = ListaEsperaMapeador.AListaEsperaConvocatoriaDto(
            convocatoriaId,
            [e3, e1, e2],
            filtroEstado: null,
            pagina: 1,
            tamano: 2);
        var filtrado = ListaEsperaMapeador.AListaEsperaConvocatoriaDto(
            convocatoriaId,
            [e3, e1, e2],
            filtroEstado: EstadoListaEspera.ElegiblePorVacante,
            pagina: 1,
            tamano: 20);

        // Assert
        sinFiltro.TotalEnListaEspera.Should().Be(3);
        sinFiltro.TotalEnEspera.Should().Be(1);
        sinFiltro.TotalElegiblesPorVacante.Should().Be(1);
        sinFiltro.TotalPromovidas.Should().Be(1);
        sinFiltro.Entradas.Total.Should().Be(3);
        sinFiltro.Entradas.Items.Select(i => i.PosicionOrden).Should().Equal(1, 2);

        filtrado.TotalEnListaEspera.Should().Be(3);
        filtrado.Entradas.Total.Should().Be(1);
        filtrado.Entradas.Items.Should().ContainSingle(i => i.Id == e2.Id && i.Estado == "ELEGIBLE_POR_VACANTE");
    }

    // HU 10.2 (RF-10): AAdjudicabilidadDto diferencia DENTRO_DE_CUPO, EN_ESPERA, ELEGIBLE_POR_VACANTE y PROMOVIDA.
    [Fact]
    public void AAdjudicabilidadDto_SegunEstadoDeEntradaListaEspera_DeterminaAdjudicabilidad()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postDentro = UuidV7.Nuevo();
        var postEspera = UuidV7.Nuevo();
        var resultadoDentro = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postDentro,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo);
        var resultadoEspera = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postEspera,
            posicionRanking: 2,
            montoEstimadoBeca: 1400.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.EnEspera(
            convocatoriaId,
            programaId,
            postEspera,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1400.00m,
            fechaIngreso: _fechaBase);

        // Act
        var dtoDentro = resultadoDentro.AAdjudicabilidadDto();
        var dtoEnEspera = resultadoEspera.AAdjudicabilidadDto(entrada);

        entrada.MarcarElegiblePorVacante(_fechaBase.AddHours(1), UsuarioSistema.Id);
        var dtoElegible = resultadoEspera.AAdjudicabilidadDto(entrada);

        var fechaPromocion = _fechaBase.AddHours(2);
        entrada.Promover(fechaPromocion, UuidV7.Nuevo(), "Vacante confirmada");
        var dtoPromovida = resultadoEspera.AAdjudicabilidadDto(entrada);

        // Assert
        dtoDentro.Adjudicable.Should().BeTrue();
        dtoDentro.PromovidaDeListaEspera.Should().BeFalse();

        dtoEnEspera.Adjudicable.Should().BeFalse();
        dtoEnEspera.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dtoEnEspera.EstadoListaEspera.Should().Be("EN_ESPERA");

        dtoElegible.Adjudicable.Should().BeFalse();
        dtoElegible.EstadoListaEspera.Should().Be("ELEGIBLE_POR_VACANTE");

        dtoPromovida.Adjudicable.Should().BeTrue();
        dtoPromovida.MotivoNoAdjudicable.Should().BeNull();
        dtoPromovida.PromovidaDeListaEspera.Should().BeTrue();
        dtoPromovida.EstadoListaEspera.Should().Be("PROMOVIDA");
        dtoPromovida.FechaPromocionListaEspera.Should().Be(fechaPromocion);
        dtoPromovida.ProgramaBecaId.Should().Be(programaId);
    }
}
