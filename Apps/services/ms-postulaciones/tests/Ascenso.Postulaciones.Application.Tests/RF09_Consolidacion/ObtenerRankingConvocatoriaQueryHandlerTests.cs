using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerRankingConvocatoria;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Caso de uso ObtenerRankingConvocatoriaQueryHandler — proyección provisional en vivo, fotografía confirmada sin MS-PRG y fail-closed.
public sealed class ObtenerRankingConvocatoriaQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static ObtenerRankingConvocatoriaQueryHandler CrearSut(
        IRankingConvocatoriaRepository? rankingRepo = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null)
        => new(
            rankingRepo ?? Substitute.For<IRankingConvocatoriaRepository>(),
            disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            proveedorMonto ?? Substitute.For<IProveedorMontoEstimadoBeca>(),
            new ObtenerRankingConvocatoriaQueryValidator());

    // HU 9.2 (RF-09): Parámetros inválidos de consulta lanzan ValidationException con RANKING_INVALIDO sin invocar repositorios.
    [Theory]
    [InlineData(true, null, 1, 20)]
    [InlineData(false, null, 0, 20)]
    [InlineData(false, null, 1, 0)]
    [InlineData(false, null, 1, 101)]
    [InlineData(false, "ADJUDICADO", 1, 20)]
    public async Task ObtenerRanking_ConParametrosInvalidos_LanzaValidacionConCodigoRankingInvalido(
        bool convocatoriaVacia,
        string? clasificacion,
        int pagina,
        int tamano)
    {
        // Arrange (Dummy repositorio)
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        var sut = CrearSut(rankingRepo: rankingRepo);
        var query = new ObtenerRankingConvocatoriaQuery(
            convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo(),
            clasificacion,
            pagina,
            tamano);

        // Act
        var accion = () => sut.HandleAsync(query);

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
        rankingRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): En estado provisional proyecta en vivo con disponibilidad, empates, advertencias, filtro y paginación.
    [Fact]
    public async Task ObtenerRanking_CuandoEsProvisional_ProyectaEnVivoConEmpatesAdvertenciasFiltroYPaginacion()
    {
        // Arrange (Stubs de lectura)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));

        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, cts.Token).Returns([r1, r2, r3]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, cts.Token)
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 2, 2, 10000.00m, 1000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId, programaBecaId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 3), cts.Token)
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1500.00m,
                [r2.PostulacionId] = 1500.00m,
                [r3.PostulacionId] = 1500.00m
            });

        var sut = CrearSut(rankingRepo, disponibilidadClient, proveedorMonto);

        // Act
        var dto = await sut.HandleAsync(
            new ObtenerRankingConvocatoriaQuery(convocatoriaId, "DENTRO_DE_CUPO", Pagina: 1, Tamano: 1),
            cts.Token);

        // Assert
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.Disponibilidad.Should().NotBeNull();
        dto.Disponibilidad!.PresupuestoDisponibleEfectivo.Should().Be(9000.00m);
        dto.TotalPostulantes.Should().Be(3);
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        dto.PuntajeEmpateEnLineaDeCorte.Should().Be(88.00m);
        dto.PostulacionesEmpatadasEnCorte.Should().Equal(r2.PostulacionId, r3.PostulacionId);
        dto.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        dto.CantidadDiscrepanciasSinRevisarEnCorte.Should().Be(1);
        dto.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(r1.PostulacionId);
        dto.Elementos.Total.Should().Be(2);
        dto.Elementos.Items.Should().ContainSingle()
            .Which.Should().Match<Application.Consolidacion.DTOs.ElementoRankingDto>(e =>
                e.PostulacionId == r1.PostulacionId && e.Clasificacion == "DENTRO_DE_CUPO");
    }

    // HU 9.2 (RF-09): Sin resultados consolidados retorna ranking provisional vacío con disponibilidad y sin consultar montos.
    [Fact]
    public async Task ObtenerRanking_SinResultadosConsolidados_RetornaProvisionalVacioSinConsultarMontos()
    {
        // Arrange (Stubs repo y disponibilidad + Dummy proveedorMonto)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 3, cuposPrograma: 2, presupuestoBruto: 6000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        var sut = CrearSut(rankingRepo, disponibilidadClient, proveedorMonto);

        // Act
        var dto = await sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId));

        // Assert
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.Disponibilidad.Should().NotBeNull();
        dto.Disponibilidad!.CuposDisponiblesEfectivos.Should().Be(2);
        dto.TotalPostulantes.Should().Be(0);
        dto.Elementos.Items.Should().BeEmpty();
        dto.Elementos.Total.Should().Be(0);
        proveedorMonto.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): En estado CONFIRMADO devuelve fotografía inmutable sin invocar clientes externos de MS-PRG.
    [Fact]
    public async Task ObtenerRanking_CuandoEstaConfirmado_DevuelveFotografiaInmutableSinInvocarMsPrg()
    {
        // Arrange (Stub con resultados confirmados + Dummies para clientes externos)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaConf = _fechaBase.AddHours(6);
        var r1 = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId, puntajeConsolidado: 95.00m, posicionRanking: 1, montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo, fechaConfirmacion: fechaConf, confirmadorId: coordinadorId);
        var r2 = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId, puntajeConsolidado: 82.00m, posicionRanking: 2, montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera, fechaConfirmacion: fechaConf, confirmadorId: coordinadorId);

        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, cts.Token).Returns([r1, r2]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();

        var sut = CrearSut(rankingRepo, disponibilidadClient, proveedorMonto);

        // Act
        var dto = await sut.HandleAsync(
            new ObtenerRankingConvocatoriaQuery(convocatoriaId, "LISTA_DE_ESPERA", Pagina: 1, Tamano: 10),
            cts.Token);

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.FechaConfirmacionRanking.Should().Be(fechaConf);
        dto.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        dto.Disponibilidad.Should().BeNull();
        dto.TotalPostulantes.Should().Be(2);
        dto.TotalDentroDeCupo.Should().Be(1);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.MontoTotalDentroDeCupo.Should().Be(1500.00m);
        dto.Elementos.Items.Should().ContainSingle()
            .Which.Should().Match<Application.Consolidacion.DTOs.ElementoRankingDto>(e =>
                e.PostulacionId == r2.PostulacionId && e.Clasificacion == "LISTA_DE_ESPERA");
        disponibilidadClient.ReceivedCalls().Should().BeEmpty();
        proveedorMonto.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09 / DEC-08): Si MS-PRG retorna null al consultar disponibilidad en provisional lanza ConvocatoriaNoEncontradaException.
    [Fact]
    public async Task ObtenerRanking_CuandoDisponibilidadEsNulaEnProvisional_LanzaConvocatoriaNoEncontrada()
    {
        // Arrange (Stub disponibilidad null)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((DisponibilidadProgramaRanking?)null);

        var sut = CrearSut(rankingRepo, disponibilidadClient);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Programa no encontrado en MS-PRG se propaga al llamador.
    [Fact]
    public async Task ObtenerRanking_CuandoProgramaBecaNoExisteEnMsPrg_PropagaProgramaBecaNoEncontrado()
    {
        // Arrange (Stub lanza ProgramaBecaNoEncontradoException)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new ProgramaBecaNoEncontradoException());

        var sut = CrearSut(rankingRepo, disponibilidadClient);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ProgramaBecaNoEncontradoException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Indisponibilidad de MS-PRG falla cerrado propagando DependenciaNoDisponibleException (503).
    [Fact]
    public async Task ObtenerRanking_CuandoMsPrgNoEstaDisponible_PropagaDependenciaNoDisponible()
    {
        // Arrange (Stub lanza DependenciaNoDisponibleException)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        var sut = CrearSut(rankingRepo, disponibilidadClient);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }
}
