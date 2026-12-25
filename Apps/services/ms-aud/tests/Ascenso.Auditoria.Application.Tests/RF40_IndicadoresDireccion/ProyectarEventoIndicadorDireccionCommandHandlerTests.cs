using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Auditoria.Application.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1 / C8 / DEC-03): Orquestación de proyección idempotente, contexto de beca y difusión post-commit.
public sealed class ProyectarEventoIndicadorDireccionCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = IndicadoresDireccionApplicationMother.FechaFija;

    private static ProyectarEventoIndicadorDireccionCommandHandler CrearSut(
        IIndicadoresDireccionRepository? repositorio = null,
        IContextoBecaHistorial? contextoHistorial = null,
        IUnitOfWork? unitOfWork = null,
        INotificadorIndicadoresDireccion? notificador = null,
        TimeProvider? timeProvider = null)
    {
        var fake = repositorio is null && unitOfWork is null ? new IndicadoresDireccionRepositorioFake() : null;
        return new ProyectarEventoIndicadorDireccionCommandHandler(
            repositorio ?? fake!,
            contextoHistorial ?? Substitute.For<IContextoBecaHistorial>(),
            unitOfWork ?? fake ?? Substitute.For<IUnitOfWork>(),
            notificador ?? Substitute.For<INotificadorIndicadoresDireccion>(),
            timeProvider ?? new RelojFijoIndicadores(_fechaFija));
    }

    // HU 40.1 (RF-40 / C8): Un evento duplicado por eventId no modifica contadores ni difunde notificación.
    [Fact]
    public async Task ProyectarEvento_CuandoEventIdYaFueProcesado_IgnoraDuplicadoYNoNotifica()
    {
        // Arrange (Fake de estado + Mock de salida para notificación)
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var comando = IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, Guid.NewGuid(), eventId: eventId);

        // Act
        var primera = await sut.HandleAsync(comando, CancellationToken.None);
        var segunda = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        primera.Should().BeTrue();
        segunda.Should().BeFalse();
        fake.Indicadores[(programaId, periodoId)].PostulantesRecibidos.Should().Be(1);
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "POSTULACION_RECIBIDA"),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): La misma postulación reenviada con distinto eventId se deduplica sin volver a incrementar ni notificar.
    [Fact]
    public async Task ProyectarPostulacion_ConMismaClaveYDistintoEventId_DeduplicaConteo()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var cmd1 = IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, postulanteId, aggregateId: Guid.Empty);
        var cmd2 = IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, postulanteId, aggregateId: Guid.Empty);

        // Act
        await sut.HandleAsync(cmd1, CancellationToken.None);
        await sut.HandleAsync(cmd2, CancellationToken.None);

        // Assert
        var indicador = fake.Indicadores[(programaId, periodoId)];
        indicador.PostulantesRecibidos.Should().Be(1);
        indicador.PostulantesActivosCiclo.Should().Be(1);
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "POSTULACION_RECIBIDA"),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): BECA_ACTIVADA y HechoHistorialBecario(ACTIVA) sobre la misma beca cuentan una sola activación.
    [Fact]
    public async Task ProyectarActivacion_DesdeHechoReportableYHistorialBecario_NoDuplicaBecasActivadas()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        // Act
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, postulanteId), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, Guid.NewGuid()), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.BecaActivada(programaId, periodoId, becaId), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.HechoHistorialBeca(becaId, programaId, periodoId, postulanteId, "ACTIVA"), CancellationToken.None);

        // Assert
        var indicador = fake.Indicadores[(programaId, periodoId)];
        indicador.PostulantesRecibidos.Should().Be(2);
        indicador.BecasActivadas.Should().Be(1);
        indicador.TasaAprobacionPorcentaje.Should().Be(50.00m);
        await notificador.Received(2).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "POSTULACION_RECIBIDA"),
            Arg.Any<CancellationToken>());
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "BECA_ACTIVADA"),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): Presupuestos en USD y VES se registran separados sin duplicar conteos operativos.
    [Fact]
    public async Task ProyectarMovimientosMultiMoneda_MismoProgramaYPeriodo_SeparaMonedasSinDuplicarConteos()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();

        // Act
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, Guid.NewGuid()), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.MovimientoPresupuestario(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 1000m, "USD"), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.MovimientoPresupuestario(TipoHechoReporte.DesembolsoConfirmado, programaId, periodoId, 300m, "USD"), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.MovimientoPresupuestario(TipoHechoReporte.DesembolsoRevertido, programaId, periodoId, 50m, "USD"), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.MovimientoPresupuestario(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 50000m, "VES"), CancellationToken.None);

        // Assert
        fake.Indicadores[(programaId, periodoId)].PostulantesRecibidos.Should().Be(1);
        var usd = fake.Presupuestos[(programaId, periodoId, "USD")];
        usd.PresupuestoGestionado.Should().Be(1000m);
        usd.PresupuestoEjecutado.Should().Be(250m);
        usd.PresupuestoDisponible.Should().Be(750m);
        var ves = fake.Presupuestos[(programaId, periodoId, "VES")];
        ves.PresupuestoGestionado.Should().Be(50000m);
        ves.PresupuestoDisponible.Should().Be(50000m);
    }

    // HU 40.1 (RF-40): Eventos ajenos a KPIs de RF-40 se registran en inbox sin alterar indicadores ni emitir push.
    [Fact]
    public async Task ProyectarEventosNoKpi_FondoDonanteResultadoYTipoEntidadNoBeca_SoloRegistraInboxSinNotificar()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();

        // Act
        var fondo = await sut.HandleAsync(new ProyectarHechoReportableIndicadorCommand(
            Guid.NewGuid(), _fechaFija, Guid.NewGuid(), TipoHechoReporte.FondoDonanteAsignado, programaId, periodoId, Monto: 500m, Moneda: "USD"), CancellationToken.None);
        var academicoDonante = await sut.HandleAsync(new ProyectarHechoReportableIndicadorCommand(
            Guid.NewGuid(), _fechaFija, Guid.NewGuid(), TipoHechoReporte.ResultadoAcademicoRegistrado, programaId, periodoId, BecaId: Guid.NewGuid()), CancellationToken.None);
        var pausa = await sut.HandleAsync(IndicadoresDireccionApplicationMother.HechoHistorialBeca(
            Guid.NewGuid(), programaId, periodoId, Guid.NewGuid(), "APROBADA_ACTIVA", tipoEntidad: "PAUSA_APLAZAMIENTO"), CancellationToken.None);

        // Assert
        fondo.Should().BeTrue();
        academicoDonante.Should().BeTrue();
        pausa.Should().BeTrue();
        fake.Inbox.Should().HaveCount(3);
        fake.Indicadores.Should().BeEmpty();
        fake.Presupuestos.Should().BeEmpty();
        await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
    }

    // HU 40.1 (RF-40): Si llega un evento académico sin contexto en indicadores ni en historial, lanza ContextoBecaNoDisponibleException.
    [Fact]
    public async Task ProyectarEventoAcademico_SinContextoDeBecaEnNingunOrigen_LanzaContextoBecaNoDisponibleYNoNotifica()
    {
        // Arrange (Stub de contexto vacío + Mock de notificador)
        var fake = new IndicadoresDireccionRepositorioFake();
        var contextoHistorial = Substitute.For<IContextoBecaHistorial>();
        contextoHistorial.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((ContextoBecaHistorial?)null);
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, contextoHistorial: contextoHistorial, unitOfWork: fake, notificador: notificador);
        var becaId = Guid.NewGuid();
        var comando = new ProyectarEvaluacionPermanenciaIndicadorCommand(Guid.NewGuid(), _fechaFija, becaId, CumpleCondiciones: false);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ContextoBecaNoDisponibleException>()
            .Where(ex => ex.BecaId == becaId);
        await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
    }

    // HU 40.1 (RF-40): Si el contexto no está en EstadoBecaIndicador, lo recupera desde IContextoBecaHistorial con FueActivada=false.
    [Fact]
    public async Task ProyectarEventoAcademico_ConRespaldoEnHistorial_MaterializaEstadoYPermiteActivacionPosteriorSinDobleConteo()
    {
        // Arrange (Stub de respaldo IContextoBecaHistorial)
        var fake = new IndicadoresDireccionRepositorioFake();
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var contextoHistorial = Substitute.For<IContextoBecaHistorial>();
        contextoHistorial.ObtenerAsync(becaId, Arg.Any<CancellationToken>())
            .Returns(new ContextoBecaHistorial(postulanteId, Guid.NewGuid(), programaId, periodoId));
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, contextoHistorial: contextoHistorial, unitOfWork: fake, notificador: notificador);

        // Act
        await sut.HandleAsync(new ProyectarReporteAcademicoIndicadorCommand(Guid.NewGuid(), _fechaFija, becaId, null, EntregaTardia: true), CancellationToken.None);
        var estadoTrasAcademico = fake.Becas[becaId];
        var fueActivadaAntes = estadoTrasAcademico.FueActivada;
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.BecaActivada(programaId, periodoId, becaId, postulanteId, fechaEventoUtc: _fechaFija.AddMinutes(5)), CancellationToken.None);

        // Assert
        fueActivadaAntes.Should().BeFalse();
        estadoTrasAcademico.FueActivada.Should().BeTrue();
        estadoTrasAcademico.EnRiesgoIncumplimiento.Should().BeTrue();
        fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento.Should().Be(1);
        fake.Indicadores[(programaId, periodoId)].BecasActivadas.Should().Be(1);
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "REPORTE_ACADEMICO_TARDIO"),
            Arg.Any<CancellationToken>());
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                n.ProgramaBecaId == programaId
                && n.PeriodoAcademicoId == periodoId
                && n.TipoEvento == "BECA_ACTIVADA"),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): Un reporte académico en plazo sin contexto previo se registra en inbox sin lanzar excepción ni notificar.
    [Fact]
    public async Task ProyectarReporteAcademico_EnPlazoSinContextoPrevio_RegistraInboxSinReintentoNiNotificacion()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var contextoHistorial = Substitute.For<IContextoBecaHistorial>();
        contextoHistorial.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((ContextoBecaHistorial?)null);
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: fake, contextoHistorial: contextoHistorial, unitOfWork: fake, notificador: notificador);
        var comando = new ProyectarReporteAcademicoIndicadorCommand(Guid.NewGuid(), _fechaFija, Guid.NewGuid(), Guid.NewGuid(), EntregaTardia: false);

        // Act
        var procesado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        procesado.Should().BeTrue();
        fake.Inbox.Should().ContainKey(comando.EventoOrigenId);
        fake.Indicadores.Should().BeEmpty();
        await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
    }

    // HU 40.1 (RF-40): Si la transacción falla/revierte, no se invoca la difusión en tiempo real.
    [Fact]
    public async Task ProyectarEvento_CuandoLaTransaccionFalla_NoDifundeNotificacion()
    {
        // Arrange (Stub de IUnitOfWork que falla al confirmar + Mock de notificador)
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Fallo simulado de commit."));
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: new IndicadoresDireccionRepositorioFake(), unitOfWork: uow, notificador: notificador);
        var comando = IndicadoresDireccionApplicationMother.PostulacionRecibida(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();
        await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
    }

    // HU 40.1 (RF-40): Un fallo del adaptador de difusión en tiempo real post-commit nunca hace fallar el consumo.
    [Fact]
    public async Task ProyectarEvento_CuandoNotificadorLanzaExcepcionPostCommit_CompletaExitosamente()
    {
        // Arrange (Fake de repositorio + Stub de notificador que lanza error)
        var fake = new IndicadoresDireccionRepositorioFake();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        notificador.NotificarActualizacionAsync(Arg.Any<IndicadorDireccionActualizadoNotificacion>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Hub temporalmente caído."));
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var comando = IndicadoresDireccionApplicationMother.PostulacionRecibida(programaId, periodoId, Guid.NewGuid());

        // Act
        var procesado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        procesado.Should().BeTrue();
        fake.TransaccionesConfirmadas.Should().Be(1);
        fake.Indicadores[(programaId, periodoId)].PostulantesRecibidos.Should().Be(1);
        await notificador.Received(1).NotificarActualizacionAsync(
            Arg.Is<IndicadorDireccionActualizadoNotificacion>(n => n.ProgramaBecaId == programaId && n.PeriodoAcademicoId == periodoId),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): La notificación se ejecuta estrictamente después de completar la transacción (post-commit).
    [Fact]
    public async Task ProyectarEvento_ConCambioReal_NotificaDespuesDeConfirmarTransaccion()
    {
        // Arrange (Spy de orden commit -> notificación)
        var fake = new IndicadoresDireccionRepositorioFake();
        var transaccionesAlNotificar = -1;
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        notificador
            .When(n => n.NotificarActualizacionAsync(Arg.Any<IndicadorDireccionActualizadoNotificacion>(), Arg.Any<CancellationToken>()))
            .Do(_ => transaccionesAlNotificar = fake.TransaccionesConfirmadas);
        var sut = CrearSut(repositorio: fake, unitOfWork: fake, notificador: notificador);
        var comando = IndicadoresDireccionApplicationMother.PostulacionRecibida(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        // Act
        await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        transaccionesAlNotificar.Should().Be(1);
    }

    // HU 40.1 (RF-40): Un payload inválido falla antes de abrir transacción y sin invocar al notificador.
    [Fact]
    public async Task ProyectarEvento_ConPayloadInvalido_LanzaIndicadorDireccionInvalidoSinAbrirTransaccion()
    {
        // Arrange (Dummy de repositorio + Mocks para garantizar cero efectos salientes)
        var repositorioDummy = Substitute.For<IIndicadoresDireccionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        var sut = CrearSut(repositorio: repositorioDummy, unitOfWork: uow, notificador: notificador);
        var comandoInvalido = IndicadoresDireccionApplicationMother.MovimientoPresupuestario(
            TipoHechoReporte.DesembolsoConfirmado,
            Guid.NewGuid(),
            Guid.NewGuid(),
            monto: 0m,
            moneda: "USD");

        // Act
        var accion = () => sut.HandleAsync(comandoInvalido, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<IndicadorDireccionInvalidoException>();
        repositorioDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().EjecutarEnTransaccionAsync(default!, default);
        await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
    }

    // HU 40.1 (RF-40): Flujo completo de riesgo académico conserva marca en SUSPENDIDA y la descuenta al regularizar o revocar.
    [Fact]
    public async Task ProyectarSeguimientoAcademico_ConSuspensionRegularizacionYConsecuencia_MantieneConteoExacto()
    {
        // Arrange
        var fake = new IndicadoresDireccionRepositorioFake();
        var sut = CrearSut(repositorio: fake, unitOfWork: fake);
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        // Act
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.BecaActivada(programaId, periodoId, becaId, postulanteId, fechaEventoUtc: _fechaFija), CancellationToken.None);
        await sut.HandleAsync(new ProyectarEvaluacionPermanenciaIndicadorCommand(Guid.NewGuid(), _fechaFija.AddMinutes(10), becaId, CumpleCondiciones: false), CancellationToken.None);
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.HechoHistorialBeca(becaId, programaId, periodoId, postulanteId, "SUSPENDIDA", fechaEventoUtc: _fechaFija.AddMinutes(15)), CancellationToken.None);
        var riesgoEnSuspendida = fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento;
        await sut.HandleAsync(new ProyectarEvaluacionPermanenciaIndicadorCommand(Guid.NewGuid(), _fechaFija.AddMinutes(5), becaId, CumpleCondiciones: true), CancellationToken.None);
        var riesgoTrasFavorableObsoleta = fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento;
        await sut.HandleAsync(new ProyectarEvaluacionPermanenciaIndicadorCommand(Guid.NewGuid(), _fechaFija.AddMinutes(20), becaId, CumpleCondiciones: true), CancellationToken.None);
        var riesgoTrasRegularizacion = fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento;
        await sut.HandleAsync(new ProyectarConsecuenciaPermanenciaIndicadorCommand(Guid.NewGuid(), _fechaFija.AddMinutes(25), becaId, "SUSPENSION"), CancellationToken.None);
        var riesgoTrasConsecuencia = fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento;
        await sut.HandleAsync(IndicadoresDireccionApplicationMother.HechoHistorialBeca(becaId, programaId, periodoId, postulanteId, "REVOCADA", fechaEventoUtc: _fechaFija.AddMinutes(30)), CancellationToken.None);

        // Assert
        riesgoEnSuspendida.Should().Be(1);
        riesgoTrasFavorableObsoleta.Should().Be(1);
        riesgoTrasRegularizacion.Should().Be(0);
        riesgoTrasConsecuencia.Should().Be(1);
        fake.Indicadores[(programaId, periodoId)].BecariosEnRiesgoIncumplimiento.Should().Be(0);
    }
}
