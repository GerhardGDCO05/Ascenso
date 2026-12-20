using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerRankingConvocatoria;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Consulta ObtenerRankingConvocatoriaQueryHandler exponiendo casos límite activos y resueltos.
public sealed class ObtenerRankingConCasoLimiteTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static ObtenerRankingConvocatoriaQueryHandler CrearSut(
        IRankingConvocatoriaRepository? rankingRepo = null,
        IDisponibilidadRankingClient? dispClient = null,
        IProveedorMontoEstimadoBeca? montoProv = null)
        => new(
            rankingRepo ?? Substitute.For<IRankingConvocatoriaRepository>(),
            dispClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            montoProv ?? Substitute.For<IProveedorMontoEstimadoBeca>(),
            new ObtenerRankingConvocatoriaQueryValidator());

    // HU 10.1 (RF-10): Consulta provisional expone caso límite presupuestario activo y postulaciones elegibles.
    [Fact]
    public async Task ObtenerRanking_EnProvisionalConCasoLimitePresupuestario_ExponeCasoLimiteActivo()
    {
        // Arrange (Stubs de entrada)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 94.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 89.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2500.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m,
            [r3.PostulacionId] = 400.00m
        };
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([r1, r2, r3]);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns(disponibilidad);
        var montoProv = Substitute.For<IProveedorMontoEstimadoBeca>();
        montoProv.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                disponibilidad.ProgramaBecaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);
        var sut = CrearSut(rankingRepo, dispClient, montoProv);

        // Act
        var dto = await sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId), CancellationToken.None);

        // Assert
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteActivo.Should().BeTrue();
        dto.TipoCasoLimiteActivo.Should().Be("CASO_LIMITE_PRESUPUESTARIO");
        dto.PresupuestoDisponibleEnCasoLimite.Should().Be(500.00m);
        dto.PostulacionesEnCasoLimiteActivo.Should().Equal(r3.PostulacionId);
        dto.TieneCasoLimiteResuelto.Should().BeFalse();
    }

    // HU 10.1 (RF-10): Consulta provisional refleja caso límite resuelto con ganador priorizado.
    [Fact]
    public async Task ObtenerRanking_EnProvisionalConEmpateResuelto_ReflejaMetadatosDeDecision()
    {
        // Arrange (Stubs de entrada)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 5000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m
        };
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2], montos, disponibilidad);
        ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            [r1, r2],
            [r2.PostulacionId],
            "Desempate resuelto con criterio documentado en comité.",
            _fechaBase.AddHours(1),
            UuidV7.Nuevo());

        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([r1, r2]);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns(disponibilidad);
        var montoProv = Substitute.For<IProveedorMontoEstimadoBeca>();
        montoProv.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                disponibilidad.ProgramaBecaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);
        var sut = CrearSut(rankingRepo, dispClient, montoProv);

        // Act
        var dto = await sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId), CancellationToken.None);

        // Assert
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteActivo.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.Elementos.Items[0].PostulacionId.Should().Be(r2.PostulacionId);
        dto.Elementos.Items[0].TipoCasoLimite.Should().Be("EMPATE_POR_CUPO");
        dto.Elementos.Items[0].SeleccionadoEnCasoLimite.Should().BeTrue();
    }

    // HU 10.1 (RF-10): Consulta de ranking confirmado preserva metadatos auditados sin consultar MS-PRG.
    [Fact]
    public async Task ObtenerRanking_EnConfirmadoConEmpateResuelto_PreservaMetadatosSinConsultarMsPrg()
    {
        // Arrange (Stub confirmado + Dummy de MS-PRG)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        const string justificacion = "Desempate resuelto con criterio documentado en comité.";
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        r2.RegistrarDecisionCasoLimite(TipoCasoLimite.EmpatePorCupo, true, justificacion, _fechaBase.AddHours(1), coordinadorId);
        r1.RegistrarDecisionCasoLimite(TipoCasoLimite.EmpatePorCupo, false, justificacion, _fechaBase.AddHours(1), coordinadorId);
        r2.ConfirmarRanking(1, 1000.00m, ClasificacionRanking.DentroDeCupo, _fechaBase.AddHours(2), coordinadorId);
        r1.ConfirmarRanking(2, 1000.00m, ClasificacionRanking.ListaDeEspera, _fechaBase.AddHours(2), coordinadorId);

        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([r1, r2]);
        var dispClientDummy = Substitute.For<IDisponibilidadRankingClient>();
        var sut = CrearSut(rankingRepo: rankingRepo, dispClient: dispClientDummy);

        // Act
        var dto = await sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId), CancellationToken.None);

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.TieneCasoLimiteActivo.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.Elementos.Items[0].PostulacionId.Should().Be(r2.PostulacionId);
        dto.Elementos.Items[0].CasoLimiteResuelto.Should().BeTrue();
        dto.Elementos.Items[0].JustificacionDesempateCasoLimite.Should().Be(justificacion);
        dto.Elementos.Items[1].PostulacionId.Should().Be(r1.PostulacionId);
        dto.Elementos.Items[1].SeleccionadoEnCasoLimite.Should().BeFalse();
        dispClientDummy.ReceivedCalls().Should().BeEmpty();
    }
}
