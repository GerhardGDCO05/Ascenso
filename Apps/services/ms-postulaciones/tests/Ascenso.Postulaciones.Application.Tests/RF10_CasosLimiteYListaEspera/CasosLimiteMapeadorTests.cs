using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Mapeo condicional de metadatos de casos límite activos y resueltos hacia DTOs.
public sealed class CasosLimiteMapeadorTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    // HU 10.1 (RF-10): ARankingProvisionalDto mapea campos de caso límite activo y deja nulos los campos de resolución.
    [Fact]
    public void ARankingProvisionalDto_ConCasoLimiteActivo_MapeaDatosDelGrupoAfectado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 10000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m
        };
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);

        // Act
        var dto = corte.ARankingProvisionalDto(filtroClasificacion: null, pagina: 1, tamano: 10);

        // Assert
        dto.TieneCasoLimiteActivo.Should().BeTrue();
        dto.TipoCasoLimiteActivo.Should().Be("EMPATE_POR_CUPO");
        dto.PostulacionesEnCasoLimiteActivo.Should().Equal(r2.PostulacionId, r3.PostulacionId);
        dto.CuposDisponiblesEnCasoLimite.Should().Be(1);
        dto.PresupuestoDisponibleEnCasoLimite.Should().Be(9000.00m);
        dto.TieneCasoLimiteResuelto.Should().BeFalse();
        dto.Elementos.Items.Should().OnlyContain(e => !e.CasoLimiteResuelto && e.TipoCasoLimite == null);
    }

    // HU 10.1 (RF-10): ADto, ADetalleDto y ARankingConfirmadoDto preservan todos los metadatos de caso límite resuelto.
    [Fact]
    public void MapeadoresConsolidacionYRanking_ConCasoLimiteResuelto_PreservanMetadatosDeDecision()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var decisorId = UuidV7.Nuevo();
        var fechaDecision = _fechaBase.AddHours(1);
        const string justificacion = "Desempate resuelto por criterio socioeconómico acreditado.";
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 5000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2], montos, disponibilidad);
        ServicioResolucionCasoLimite.AplicarResolucion(corteInicial, [r1, r2], [r2.PostulacionId], justificacion, fechaDecision, decisorId);

        // Act
        var resultadoDto = r2.ADto();
        var detalleDto = r1.ADetalleDto([]);
        var corteResuelto = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2], montos, disponibilidad);
        var provisionalDto = corteResuelto.ARankingProvisionalDto(filtroClasificacion: null, pagina: 1, tamano: 10);

        r2.ConfirmarRanking(1, 1000.00m, ClasificacionRanking.DentroDeCupo, _fechaBase.AddHours(2), decisorId);
        r1.ConfirmarRanking(2, 1000.00m, ClasificacionRanking.ListaDeEspera, _fechaBase.AddHours(2), decisorId);
        var confirmadoDto = RankingMapeador.ARankingConfirmadoDto(
            convocatoriaId,
            [r1, r2],
            disponibilidad: disponibilidad,
            filtroClasificacion: null,
            pagina: 1,
            tamano: 10);

        // Assert
        resultadoDto.TipoCasoLimite.Should().Be("EMPATE_POR_CUPO");
        resultadoDto.SeleccionadoEnCasoLimite.Should().BeTrue();
        resultadoDto.JustificacionDesempateCasoLimite.Should().Be(justificacion);
        resultadoDto.DecididoPorUsuarioId.Should().Be(decisorId);
        resultadoDto.FechaDecisionCasoLimite.Should().Be(fechaDecision);

        detalleDto.TipoCasoLimite.Should().Be("EMPATE_POR_CUPO");
        detalleDto.SeleccionadoEnCasoLimite.Should().BeFalse();

        provisionalDto.TieneCasoLimiteActivo.Should().BeFalse();
        provisionalDto.TieneCasoLimiteResuelto.Should().BeTrue();
        provisionalDto.Elementos.Items[0].PostulacionId.Should().Be(r2.PostulacionId);
        provisionalDto.Elementos.Items[0].CasoLimiteResuelto.Should().BeTrue();

        confirmadoDto.TieneCasoLimiteActivo.Should().BeFalse();
        confirmadoDto.TieneCasoLimiteResuelto.Should().BeTrue();
        confirmadoDto.Elementos.Items[0].PostulacionId.Should().Be(r2.PostulacionId);
        confirmadoDto.Elementos.Items[0].SeleccionadoEnCasoLimite.Should().BeTrue();
        confirmadoDto.Elementos.Items[1].PostulacionId.Should().Be(r1.PostulacionId);
        confirmadoDto.Elementos.Items[1].SeleccionadoEnCasoLimite.Should().BeFalse();
    }
}
