using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Servicios;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Adaptador GeneradorListaEsperaRankingAdapter y su integración atómica en ConfirmarRankingConvocatoriaCommandHandler.
public sealed class GeneradorListaEsperaRankingTests
{
    private static readonly DateTimeOffset _inicioRevision = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _cierreRevision = new(2026, 11, 20, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _ahoraCerrado = new(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);

    private static GeneradorListaEsperaRankingAdapter CrearSut(IEntradaListaEsperaRepository? repo = null)
        => new(repo ?? Substitute.For<IEntradaListaEsperaRepository>());

    // HU 10.2 (RF-10): Encola entradas secuenciales 1..M en EN_ESPERA sin invocar guardado por separado.
    [Fact]
    public async Task GenerarDesdeRankingConfirmado_ConResultadosEnListaEspera_EncolaEnOrdenSecuencial()
    {
        // Arrange (Spy de salida sobre AgregarRangoAsync)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var repo = Substitute.For<IEntradaListaEsperaRepository>();
        IReadOnlyCollection<EntradaListaEspera>? capturadas = null;
        repo.AgregarRangoAsync(
                Arg.Do<IReadOnlyCollection<EntradaListaEspera>>(e => capturadas = e),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var r1 = ResultadoConsolidadoMother.ConfirmadoConDetalle(convocatoriaId, puntajeConsolidado: 95.00m, posicionRanking: 1, montoEstimadoBeca: 1500.00m, clasificacion: ClasificacionRanking.DentroDeCupo);
        var r2 = ResultadoConsolidadoMother.ConfirmadoConDetalle(convocatoriaId, puntajeConsolidado: 90.00m, posicionRanking: 2, montoEstimadoBeca: 1400.00m, clasificacion: ClasificacionRanking.DentroDeCupo);
        var r3 = ResultadoConsolidadoMother.ConfirmadoConDetalle(convocatoriaId, puntajeConsolidado: 85.00m, posicionRanking: 3, montoEstimadoBeca: 1500.00m, clasificacion: ClasificacionRanking.ListaDeEspera);
        var r4 = ResultadoConsolidadoMother.ConfirmadoConDetalle(convocatoriaId, puntajeConsolidado: 80.00m, posicionRanking: 4, montoEstimadoBeca: 1200.00m, clasificacion: ClasificacionRanking.ListaDeEspera);
        var sut = CrearSut(repo);
        using var cts = new CancellationTokenSource();

        // Act
        var cantidad = await sut.GenerarDesdeRankingConfirmadoAsync(
            convocatoriaId,
            programaId,
            [r4, r1, r3, r2],
            _ahoraCerrado,
            coordinadorId,
            cts.Token);

        // Assert
        sut.Should().BeAssignableTo<IGeneradorListaEsperaRanking>();
        cantidad.Should().Be(2);
        await repo.Received(1).AgregarRangoAsync(Arg.Any<IReadOnlyCollection<EntradaListaEspera>>(), cts.Token);
        capturadas.Should().NotBeNull();
        var lista = capturadas!.ToArray();
        lista.Select(e => (e.PostulacionId, e.PosicionOrden, e.MontoEstimadoBecaSnapshot, e.Estado))
            .Should().Equal(
                (r3.PostulacionId, 1, 1500.00m, EstadoListaEspera.EnEspera),
                (r4.PostulacionId, 2, 1200.00m, EstadoListaEspera.EnEspera));
    }

    // HU 10.2 (RF-10): Cuando todos los resultados están DENTRO_DE_CUPO no invoca AgregarRangoAsync.
    [Fact]
    public async Task GenerarDesdeRankingConfirmado_CuandoTodosDentroDeCupo_NoInvocaAgregarRango()
    {
        // Arrange (Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IEntradaListaEsperaRepository>();
        var r1 = ResultadoConsolidadoMother.ConfirmadoConDetalle(convocatoriaId, posicionRanking: 1, clasificacion: ClasificacionRanking.DentroDeCupo);
        var sut = CrearSut(repo);

        // Act
        var cantidad = await sut.GenerarDesdeRankingConfirmadoAsync(
            convocatoriaId,
            UuidV7.Nuevo(),
            [r1],
            _ahoraCerrado,
            UuidV7.Nuevo(),
            CancellationToken.None);

        // Assert
        cantidad.Should().Be(0);
        await repo.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
    }

    // HU 10.2 (RF-10): ConfirmarRanking invoca al generador de lista de espera antes del único GuardarCambiosAsync.
    [Fact]
    public async Task ConfirmarRanking_ConListaDeEspera_EncolaEntradasAntesDelUnicoGuardarCambios()
    {
        // Arrange (Stubs de entrada + Spies de salida para atomicidad)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _inicioRevision);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 85.00m, fechaConsolidacion: _inicioRevision);
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 75.00m, fechaConsolidacion: _inicioRevision);

        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns([r1, r2, r3]);
        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>()).Returns(false);
        var convClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(convocatoriaId, EstadoConvocatoriaExterna.Publicada, _inicioRevision, _cierreRevision));
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 5000.00m));
        var montoProv = Substitute.For<IProveedorMontoEstimadoBeca>();
        montoProv.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                programaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1500.00m,
                [r2.PostulacionId] = 1400.00m,
                [r3.PostulacionId] = 1200.00m
            });

        var ordenEjecucion = new List<string>();
        IReadOnlyCollection<EntradaListaEspera>? entradasCreadas = null;
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.AgregarRangoAsync(
                Arg.Do<IReadOnlyCollection<EntradaListaEspera>>(e =>
                {
                    ordenEjecucion.Add("AgregarRango");
                    entradasCreadas = e;
                }),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                ordenEjecucion.Add("GuardarCambios");
                return Task.FromResult(5);
            });

        var handler = new ConfirmarRankingConvocatoriaCommandHandler(
            ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            rankingRepo,
            estadoRepo,
            convClient,
            dispClient,
            montoProv,
            CrearSut(entradaRepo),
            uow,
            new ConfirmarRankingConvocatoriaCommandValidator(),
            new FakeTimeProvider(_ahoraCerrado));

        // Act
        var dto = await handler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        ordenEjecucion.Should().Equal("AgregarRango", "GuardarCambios");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        entradasCreadas!.Select(e => (e.PostulacionId, e.PosicionOrden))
            .Should().Equal((r2.PostulacionId, 1), (r3.PostulacionId, 2));
    }
}
