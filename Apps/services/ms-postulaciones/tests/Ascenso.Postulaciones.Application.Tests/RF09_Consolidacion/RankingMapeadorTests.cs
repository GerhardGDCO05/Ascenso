using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): RankingMapeador — proyecciones condicionales de ranking provisional/confirmado, ordenamiento, advertencias de corte y adjudicabilidad.
public sealed class RankingMapeadorTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    // HU 9.2 (RF-09): ARankingProvisionalDto aplica filtro por clasificación y paginación conservando totales globales del corte.
    [Fact]
    public void ARankingProvisionalDto_ConFiltroYPaginacion_FiltraItemsYConservaTotalesGlobales()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 75.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId, programaBecaId, cuposAsignados: 3, cuposPrograma: 1, presupuestoBruto: 5000.00m, renovaciones: 1000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1500.00m,
            [r2.PostulacionId] = 1500.00m,
            [r3.PostulacionId] = 1500.00m
        };
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);

        // Act
        var dto = corte.ARankingProvisionalDto(
            filtroClasificacion: ClasificacionRanking.ListaDeEspera,
            pagina: 1,
            tamano: 1);

        // Assert
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.Disponibilidad.Should().NotBeNull();
        dto.Disponibilidad!.CuposDisponiblesEfectivos.Should().Be(1);
        dto.Disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(4000.00m);
        dto.TotalPostulantes.Should().Be(3);
        dto.TotalDentroDeCupo.Should().Be(1);
        dto.TotalListaDeEspera.Should().Be(2);
        dto.MontoTotalDentroDeCupo.Should().Be(1500.00m);
        dto.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        dto.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(r2.PostulacionId);
        dto.Elementos.Total.Should().Be(2);
        dto.Elementos.Items.Should().ContainSingle()
            .Which.Should().Match<ElementoRankingDto>(e =>
                e.PostulacionId == r2.PostulacionId
                && e.PosicionRanking == 2
                && e.Clasificacion == "LISTA_DE_ESPERA"
                && e.AfectaAdvertenciaDiscrepanciaEnCorte);
    }

    // HU 9.2 (RF-09): ARankingConfirmadoDto ordena por PosicionRanking, calcula advertencia de discrepancia solo en cupo y primer grupo de espera, y filtra/pagina.
    [Fact]
    public void ARankingConfirmadoDto_DesordenadoConDiscrepanciasEnCorteYLejanas_OrdenaYCalculaAdvertenciaEnCorte()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaConf = _fechaBase.AddHours(5);

        var r1 = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId, puntajeConsolidado: 95.00m, posicionRanking: 1, montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo, conDiscrepancia: true, fechaConfirmacion: fechaConf, confirmadorId: coordinadorId);
        var r2 = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId, puntajeConsolidado: 82.00m, posicionRanking: 2, montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera, conDiscrepancia: true, fechaConfirmacion: fechaConf, confirmadorId: coordinadorId);
        var r3 = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId, puntajeConsolidado: 70.00m, posicionRanking: 3, montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera, conDiscrepancia: true, fechaConfirmacion: fechaConf, confirmadorId: coordinadorId);

        // Act
        var dto = RankingMapeador.ARankingConfirmadoDto(
            convocatoriaId,
            [r3, r2, r1],
            disponibilidad: null,
            filtroClasificacion: null,
            pagina: 1,
            tamano: 20);

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.Disponibilidad.Should().BeNull();
        dto.TotalDentroDeCupo.Should().Be(1);
        dto.TotalListaDeEspera.Should().Be(2);
        dto.MontoTotalDentroDeCupo.Should().Be(1500.00m);
        dto.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        dto.CantidadDiscrepanciasSinRevisarEnCorte.Should().Be(2);
        dto.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(r1.PostulacionId, r2.PostulacionId);
        dto.Elementos.Items.Select(e => (e.PosicionRanking, e.AfectaAdvertenciaDiscrepanciaEnCorte)).Should().Equal(
            (1, true),
            (2, true),
            (3, false));
    }

    // HU 9.2 (RF-09): ARankingConfirmadoDto lanza InvalidOperationException si recibe un resultado todavía PROVISIONAL.
    [Fact]
    public void ARankingConfirmadoDto_ConResultadoProvisional_LanzaInvalidOperationException()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);

        // Act
        var accion = () => RankingMapeador.ARankingConfirmadoDto(convocatoriaId, [provisional]);

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    // HU 9.2 (RF-09): AAdjudicabilidadDto asigna MotivoRankingNoConfirmado cuando el resultado sigue en PROVISIONAL.
    [Fact]
    public void AAdjudicabilidadDto_ConResultadoProvisional_RetornaNoAdjudicablePorRankingNoConfirmado()
    {
        // Arrange
        var provisional = ResultadoConsolidadoMother.Provisional(puntajeConsolidado: 90.00m);

        // Act
        var dto = provisional.AAdjudicabilidadDto();

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        dto.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
    }

    // HU 9.2 (RF-09): AAdjudicabilidadDto marca Adjudicable=true y sin motivo cuando está CONFIRMADO dentro de cupo.
    [Fact]
    public void AAdjudicabilidadDto_ConResultadoConfirmadoDentroDeCupo_RetornaAdjudicableSinMotivo()
    {
        // Arrange
        var dentro = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo);

        // Act
        var dto = dentro.AAdjudicabilidadDto();

        // Assert
        dto.Adjudicable.Should().BeTrue();
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("DENTRO_DE_CUPO");
    }

    // HU 9.2 (RF-09): AAdjudicabilidadDto asigna MotivoFueraDeCupoEnListaDeEspera cuando está CONFIRMADO en lista de espera sin promoción.
    [Fact]
    public void AAdjudicabilidadDto_ConResultadoConfirmadoEnListaDeEspera_RetornaNoAdjudicableFueraDeCupo()
    {
        // Arrange
        var espera = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            posicionRanking: 2,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);

        // Act
        var dto = espera.AAdjudicabilidadDto();

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("LISTA_DE_ESPERA");
    }
}
