using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Comandos.PromoverCandidatoListaEspera;
using Ascenso.Postulaciones.Application.ListaEspera.DTOs;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Caso de uso PromoverCandidatoListaEsperaCommandHandler — orden FIFO, disponibilidad MS-PRG y persistencia.
public sealed class PromoverCandidatoListaEsperaCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaIngreso = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _ahora = new(2026, 11, 27, 16, 0, 0, TimeSpan.Zero);

    private static PromoverCandidatoListaEsperaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IGestorConcurrenciaListaEspera? gestor = null,
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IDisponibilidadRankingClient? dispClient = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            gestor ?? Substitute.For<IGestorConcurrenciaListaEspera>(),
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            dispClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new PromoverCandidatoListaEsperaCommandValidator(),
            new FakeTimeProvider(_ahora));

    // HU 10.2 (RF-10): Comando inválido lanza ValidationException sin persistir.
    [Fact]
    public async Task PromoverCandidato_ConComandoInvalido_LanzaValidationExceptionYNoPersiste()
    {
        // Arrange (Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(Guid.Empty), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Usuario no autenticado lanza 401 NoAutenticadoException sin persistir.
    [Fact]
    public async Task PromoverCandidato_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(), uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which.EstadoHttp.Should().Be(401);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Promueve candidato por ID desde ELEGIBLE_POR_VACANTE verificando MS-PRG y monto consolidado.
    [Fact]
    public async Task PromoverCandidato_PorIdConFifoYDisponibilidadValida_PromueveYPersiste()
    {
        // Arrange (Stubs de entrada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var fechaElegibilidad = _fechaIngreso.AddHours(2);
        var e1 = EntradaListaEsperaMother.ElegiblePorVacante(
            convocatoriaId,
            postulacionId: postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m,
            fechaIngreso: _fechaIngreso,
            fechaElegibilidad: fechaElegibilidad);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2, montoEstimadoBecaSnapshot: 1100.00m);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1, e2]);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.ConfirmadoConDetalle(
                convocatoriaId,
                postulacionId,
                posicionRanking: 3,
                montoEstimadoBeca: 1500.00m,
                clasificacion: ClasificacionRanking.ListaDeEspera));
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 2000.00m));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            gestor: gestor,
            resultadoRepo: resultadoRepo,
            dispClient: dispClient,
            uow: uow);
        using var cts = new CancellationTokenSource();

        // Act
        var dto = await sut.HandleAsync(
            new PromoverCandidatoListaEsperaCommand(convocatoriaId, e1.Id, "  Vacante confirmada  "),
            cts.Token);

        // Assert
        dto.HabilitadaParaAdjudicacion.Should().BeTrue();
        dto.Entrada.Id.Should().Be(e1.Id);
        dto.Entrada.Estado.Should().Be("PROMOVIDA");
        dto.Entrada.PromovidoPorUsuarioId.Should().Be(coordinadorId);
        dto.Entrada.FechaPromocion.Should().Be(_ahora);
        dto.Entrada.FechaElegibilidad.Should().Be(fechaElegibilidad);
        dto.Entrada.MotivoPromocion.Should().Be("Vacante confirmada");
        dto.DisponibilidadVerificada.CuposDisponiblesEfectivos.Should().Be(1);
        dto.DisponibilidadVerificada.PresupuestoDisponibleEfectivo.Should().Be(2000.00m);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 10.2 (RF-10): Cuando EntradaListaEsperaId es nulo, promueve el siguiente pendiente en cola FIFO usando el snapshot si no hay consolidado.
    [Fact]
    public async Task PromoverCandidato_SinIdEspecifico_PromueveSiguienteEnColaYPersiste()
    {
        // Arrange (Stubs de entrada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2, montoEstimadoBecaSnapshot: 1400.00m);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1, e2]);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(e2.PostulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 1400.00m));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            gestor: gestor,
            resultadoRepo: resultadoRepo,
            dispClient: dispClient,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new PromoverCandidatoListaEsperaCommand(convocatoriaId, EntradaListaEsperaId: null, MotivoPromocion: null),
            CancellationToken.None);

        // Assert
        dto.HabilitadaParaAdjudicacion.Should().BeTrue();
        dto.Entrada.Id.Should().Be(e2.Id);
        dto.Entrada.Estado.Should().Be("PROMOVIDA");
        dto.Entrada.FechaElegibilidad.Should().BeNull();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 10.2 (RF-10): Saltar orden FIFO lanza 409 OrdenListaEsperaVioladoException sin consultar MS-PRG ni persistir.
    [Fact]
    public async Task PromoverCandidato_ViolandoOrdenFifo_LanzaOrdenVioladoYSinPersistir()
    {
        // Arrange (Stubs de cola + Dummy MS-PRG + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1, e2, e3]);
        var dispClientDummy = Substitute.For<IDisponibilidadRankingClient>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, dispClient: dispClientDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, e3.Id), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<OrdenListaEsperaVioladoException>()).Which.EstadoHttp.Should().Be(409);
        dispClientDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Promover entrada ya promovida lanza 409 EntradaListaEsperaYaPromovidaException sin persistir.
    [Fact]
    public async Task PromoverCandidato_CuandoYaFuePromovido_LanzaYaPromovidaYNoPersiste()
    {
        // Arrange (Stub + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, e1.Id), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<EntradaListaEsperaYaPromovidaException>()).Which.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): ID inexistente lanza 404 EntradaListaEsperaNoEncontradaException sin persistir.
    [Fact]
    public async Task PromoverCandidato_ConIdInexistente_LanzaEntradaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<EntradaListaEsperaNoEncontradaException>()).Which.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Sin candidatos pendientes lanza 404 ListaEsperaSinCandidatosException sin persistir.
    [Fact]
    public async Task PromoverCandidato_SinCandidatosPendientes_LanzaSinCandidatosYNoPersiste()
    {
        // Arrange (Stub + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<ListaEsperaSinCandidatosException>()).Which.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Sin cupo en MS-PRG lanza 409 SinCupoDisponiblePromocionException sin mutar ni persistir.
    [Fact]
    public async Task PromoverCandidato_SinCupoEnMsPrg_LanzaSinCupoYNoPersiste()
    {
        // Arrange (Stubs sin cupo + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 1, montoEstimadoBecaSnapshot: 1000.00m);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 0, presupuestoBruto: 5000.00m));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, dispClient: dispClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, e1.Id), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<SinCupoDisponiblePromocionException>()).Which.EstadoHttp.Should().Be(409);
        e1.Estado.Should().Be(EstadoListaEspera.EnEspera);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Presupuesto insuficiente frente al monto consolidado lanza 422 PresupuestoInsuficientePromocionException sin persistir.
    [Fact]
    public async Task PromoverCandidato_ConPresupuestoInsuficienteContraMontoConsolidado_Lanza422YNoPersiste()
    {
        // Arrange (Stubs presupuesto < monto consolidado + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, postulacionId: postId, posicionOrden: 1, montoEstimadoBecaSnapshot: 1000.00m);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.ConfirmadoConDetalle(
                convocatoriaId,
                postId,
                posicionRanking: 2,
                montoEstimadoBeca: 2000.00m,
                clasificacion: ClasificacionRanking.ListaDeEspera));
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 1500.00m));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, resultadoRepo: resultadoRepo, dispClient: dispClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, e1.Id), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<PresupuestoInsuficientePromocionException>()).Which.EstadoHttp.Should().Be(422);
        e1.Estado.Should().Be(EstadoListaEspera.EnEspera);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Si MS-PRG retorna null, programa no encontrado o 503 falla cerrado sin persistir.
    [Fact]
    public async Task PromoverCandidato_CuandoMsPrgNoEncuentraConvocatoria_Lanza404YNoPersiste()
    {
        // Arrange (Stub null + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((DisponibilidadProgramaRanking?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, dispClient: dispClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>()).Which.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Si MS-PRG está indisponible propaga 503 DependenciaNoDisponibleException sin persistir.
    [Fact]
    public async Task PromoverCandidato_CuandoMsPrgEstaIndisponible_Lanza503YNoPersiste()
    {
        // Arrange (Stub 503 + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, dispClient: dispClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which.EstadoHttp.Should().Be(503);
        e1.Estado.Should().Be(EstadoListaEspera.EnEspera);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    private static IGestorConcurrenciaListaEspera CrearGestorConEntradas(
        Guid convocatoriaId,
        IReadOnlyList<EntradaListaEspera> entradas)
    {
        var gestor = Substitute.For<IGestorConcurrenciaListaEspera>();
        gestor.EjecutarConBloqueoConvocatoriaAsync(
                convocatoriaId,
                Arg.Any<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<PromocionListaEsperaDto>>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var accion = callInfo.ArgAt<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<PromocionListaEsperaDto>>>(1);
                var token = callInfo.ArgAt<CancellationToken>(2);
                return accion(entradas, token);
            });
        return gestor;
    }
}
