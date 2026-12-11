using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Interacción de ConfirmarRankingConvocatoriaCommandHandler con decisiones de casos límite resueltas e invalidadas.
public sealed class ConfirmarRankingConCasoLimiteTests
{
    private static readonly DateTimeOffset _inicioRevision = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _cierreRevision = new(2026, 11, 20, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _ahoraCerrado = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    private static ConfirmarRankingConvocatoriaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRankingConvocatoriaRepository? rankingRepo = null,
        IConsultaEstadoEvaluacionesConvocatoriaRepository? estadoRepo = null,
        IConvocatoriaEvaluacionClient? convClient = null,
        IDisponibilidadRankingClient? dispClient = null,
        IProveedorMontoEstimadoBeca? montoProv = null,
        IGeneradorListaEsperaRanking? generadorListaEspera = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            rankingRepo ?? Substitute.For<IRankingConvocatoriaRepository>(),
            estadoRepo ?? Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>(),
            convClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            dispClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            montoProv ?? Substitute.For<IProveedorMontoEstimadoBeca>(),
            generadorListaEspera ?? Substitute.For<IGeneradorListaEsperaRanking>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new ConfirmarRankingConvocatoriaCommandValidator(),
            new FakeTimeProvider(_ahoraCerrado));

    // HU 10.1 (RF-10): Un empate resuelto válidamente desbloquea la confirmación y preserva los metadatos auditables.
    [Fact]
    public async Task ConfirmarRanking_ConEmpateResueltoValidamente_ConfirmaYPreservaMetadatos()
    {
        // Arrange (Stubs de entrada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(2));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 10000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m
        };
        const string justificacion = "Desempate resuelto seleccionando postulante 3 por vulnerabilidad.";
        var corteInicial = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);
        ServicioResolucionCasoLimite.AplicarResolucion(corteInicial, [r1, r2, r3], [r3.PostulacionId], justificacion, _ahoraCerrado.AddMinutes(-30), coordinadorId);

        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            rankingRepo: rankingRepo,
            estadoRepo: estadoRepo,
            convClient: convClient,
            dispClient: dispClient,
            montoProv: montoProv,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        r3.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        r3.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        r3.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        r3.SeleccionadoEnCasoLimite.Should().BeTrue();
        r3.JustificacionDesempateCasoLimite.Should().Be(justificacion);
        r2.Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
        r2.SeleccionadoEnCasoLimite.Should().BeFalse();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 10.1 (RF-10): Si los cupos bajan tras resolver el empate, confirmar vuelve a rechazar con 422 EMPATES_SIN_RESOLVER sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoCuposBajanTrasResolverEmpate_RebloqueaCon422YNoPersiste()
    {
        // Arrange (Stubs con cupo reducido + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(2));
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            [r1, r2, r3],
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 10000.00m));
        ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            [r1, r2, r3],
            [r1.PostulacionId, r2.PostulacionId],
            "Se seleccionan dos de los tres empatados con cupo inicial de 2.",
            _ahoraCerrado.AddMinutes(-20),
            coordinadorId);

        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) = ConfigurarPrecondiciones(
            convocatoriaId,
            [r1, r2, r3],
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 10000.00m),
            montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoRepo: estadoRepo,
            convClient: convClient,
            dispClient: dispClient,
            montoProv: montoProv,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<EmpatesSinResolverEnCorteException>()).Which;
        ex.Codigo.Should().Be("EMPATES_SIN_RESOLVER");
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Si el presupuesto baja tras resolver caso límite presupuestario, confirmar lanza 422 DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoPresupuestoBajaTrasCasoLimitePresupuestario_Lanza422YNoPersiste()
    {
        // Arrange (Stubs con presupuesto reducido + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 94.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 89.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 80.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(2));
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m,
            [r3.PostulacionId] = 400.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            [r1, r2, r3],
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2500.00m));
        ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            [r1, r2, r3],
            [r3.PostulacionId],
            "Asignación de saldo remanente a postulante 3 por $400.",
            _ahoraCerrado.AddMinutes(-20),
            coordinadorId);

        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) = ConfigurarPrecondiciones(
            convocatoriaId,
            [r1, r2, r3],
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2200.00m),
            montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoRepo: estadoRepo,
            convClient: convClient,
            dispClient: dispClient,
            montoProv: montoProv,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<DecisionCasoLimiteInvalidaPorDisponibilidadException>()).Which;
        ex.Codigo.Should().Be("DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD");
        ex.EstadoHttp.Should().Be(422);
        r1.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        r3.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    private static (
        IRankingConvocatoriaRepository RankingRepo,
        IConsultaEstadoEvaluacionesConvocatoriaRepository EstadoRepo,
        IConvocatoriaEvaluacionClient ConvClient,
        IDisponibilidadRankingClient DispClient,
        IProveedorMontoEstimadoBeca MontoProv)
        ConfigurarPrecondiciones(
            Guid convocatoriaId,
            IReadOnlyList<ResultadoConsolidadoRanking> resultados,
            DisponibilidadProgramaRanking disponibilidad,
            IReadOnlyDictionary<Guid, decimal> montos)
    {
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(resultados);

        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var convClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(convocatoriaId, EstadoConvocatoriaExterna.Cerrada, _inicioRevision, _cierreRevision));

        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(disponibilidad);

        var montoProv = Substitute.For<IProveedorMontoEstimadoBeca>();
        montoProv.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                disponibilidad.ProgramaBecaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);

        return (rankingRepo, estadoRepo, convClient, dispClient, montoProv);
    }
}
