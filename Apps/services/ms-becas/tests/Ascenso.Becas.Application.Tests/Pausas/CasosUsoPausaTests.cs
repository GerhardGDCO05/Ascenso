using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Application.Tests.Dobles;
using Ascenso.Becas.Application.Tests.Otorgamiento;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Pausas.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Agregados;
using Ascenso.Becas.Domain.SeguimientoAcademico.Datos;
using Ascenso.Becas.Domain.ValueObjects;
using NSubstitute;

namespace Ascenso.Becas.Application.Tests.Pausas;

public sealed class CasosUsoPausaTests
{
    [Fact]
    public async Task SolicitarFallaCerradoSinPoliticaOficial()
    {
        var escenario = new Escenario();
        escenario.Configuracion.ObtenerAsync(escenario.Beca.ProgramaBecaId,
                escenario.PeriodoId,
                Arg.Any<CancellationToken>())
            .Returns((ConfiguracionPausaPrograma?)null);

        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.ConfiguracionProgramaNoDisponibleException>(
            () => escenario.Casos.HandleAsync(new SolicitarPausaCommand(
                escenario.Datos())));
        await escenario.Pausas.DidNotReceive().AgregarAsync(
            Arg.Any<PausaAplazamiento>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SolicitarGuardaLaPausaConElMaximoDelPrograma()
    {
        var escenario = new Escenario();
        var id = await escenario.Casos.HandleAsync(
            new SolicitarPausaCommand(escenario.Datos()));

        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(1, escenario.Unidad.Confirmaciones);
        await escenario.Pausas.Received(1).AgregarAsync(
            Arg.Is<PausaAplazamiento>(pausa => pausa.Id == id
                && pausa.Estado == EstadoPausa.Solicitada),
            Arg.Any<CancellationToken>());
        Assert.Equal(EstadoBeca.Activa, escenario.Beca.Estado);
        Assert.Contains(escenario.Outbox.Pendientes,
            evento => evento is PausaBecaSolicitadaEvento solicitud
                && solicitud.PausaId == id);
        await escenario.Periodos.Received(1).ObtenerActualAsync(
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SolicitarFallaCerradoSiElPeriodoActualEsOtro()
    {
        var escenario = new Escenario();
        escenario.Periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
            .Returns(new ResultadoPeriodoAcademico(Guid.CreateVersion7(),
                "2026-2", "Periodo siguiente", 2, new DateOnly(2026, 11, 1),
                new DateOnly(2027, 3, 31), "ACTIVO", true));

        var error = await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.DependenciaNoDisponibleException>(
            () => escenario.Casos.HandleAsync(new SolicitarPausaCommand(
                escenario.Datos())));

        Assert.Equal(503, error.EstadoHttp);
        await escenario.Configuracion.DidNotReceive().ObtenerAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await escenario.Pausas.DidNotReceive().AgregarAsync(
            Arg.Any<PausaAplazamiento>(), Arg.Any<CancellationToken>());
        Assert.Empty(escenario.Outbox.Pendientes);
    }

    [Fact]
    public async Task SolicitarFallaCerradoSiMsPltNoResponde()
    {
        var escenario = new Escenario();
        escenario.Periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ResultadoPeriodoAcademico>(
                new HttpRequestException("MS-PLT no disponible")));

        var error = await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.DependenciaNoDisponibleException>(
            () => escenario.Casos.HandleAsync(new SolicitarPausaCommand(
                escenario.Datos())));

        Assert.Equal(503, error.EstadoHttp);
        await escenario.Pausas.DidNotReceive().AgregarAsync(
            Arg.Any<PausaAplazamiento>(), Arg.Any<CancellationToken>());
        Assert.Empty(escenario.Outbox.Pendientes);
    }

    [Fact]
    public async Task SolicitarRechazaDuracionMayorAlMaximoOficial()
    {
        var escenario = new Escenario();
        escenario.Configuracion.ObtenerAsync(escenario.ProgramaId, escenario.PeriodoId,
            Arg.Any<CancellationToken>()).Returns(new ConfiguracionPausaPrograma(1));
        var datos = escenario.Datos() with { DuracionPeriodosSolicitada = 2 };

        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.SolicitudInvalidaException>(() =>
            escenario.Casos.HandleAsync(new SolicitarPausaCommand(datos)));
        await escenario.Pausas.DidNotReceive().AgregarAsync(
            Arg.Any<PausaAplazamiento>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SolicitarRechazaProgramaQueNoHabilitaPausas()
    {
        var escenario = new Escenario();
        escenario.Configuracion.ObtenerAsync(escenario.ProgramaId, escenario.PeriodoId,
            Arg.Any<CancellationToken>()).Returns(new ConfiguracionPausaPrograma(0));

        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.ConflictoOperacionException>(
            () => escenario.Casos.HandleAsync(new SolicitarPausaCommand(escenario.Datos())));
        await escenario.Pausas.DidNotReceive().AgregarAsync(
            Arg.Any<PausaAplazamiento>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AprobarSuspendeBecaYVinculaLaPausa()
    {
        var escenario = new Escenario();
        var pausa = escenario.CrearPausa();
        escenario.Pausas.ObtenerParaActualizarAsync(pausa.Id,
            Arg.Any<CancellationToken>()).Returns(pausa);

        var suspensionId = await escenario.Casos.HandleAsync(new EvaluarPausaCommand(
            pausa.Id, true, "Licencia médica aprobada", new DateOnly(2026, 12, 1)));

        Assert.Equal(EstadoPausa.AprobadaActiva, pausa.Estado);
        Assert.Equal(EstadoBeca.Suspendida, escenario.Beca.Estado);
        Assert.Null(escenario.Beca.FechaConclusionORevocacion);
        Assert.False(escenario.Beca.HabilitadaParaDesembolso);
        Assert.Equal(suspensionId, pausa.SuspensionDesembolsoId);
        Assert.Contains(escenario.Outbox.Pendientes,
            evento => evento is PausaBecaAprobadaEvento aprobacion
                && aprobacion.SuspensionId == suspensionId);
        Assert.Equal(new DateOnly(2026, 12, 1),
            Assert.Single(escenario.Outbox.Pendientes
                .OfType<PausaBecaAprobadaEvento>()).FechaRevisionObligatoria);
        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.ConflictoOperacionException>(
            () => escenario.Casos.HandleAsync(new EvaluarPausaCommand(
                pausa.Id, true, "Licencia médica aprobada",
                new DateOnly(2026, 12, 1))));
        Assert.Single(escenario.Outbox.Pendientes.OfType<PausaBecaAprobadaEvento>());
        Assert.Contains(escenario.Beca.Suspensiones, suspension =>
            suspension.Id == suspensionId && suspension.TipoSuspension == TipoSuspensionBeca.PausaAplazamiento);
        await escenario.Movimientos.Received(1).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(movimiento =>
                movimiento.Tipo == TipoMovimientoPresupuestoPrograma.Suspension
                && movimiento.ReferenciaId == pausa.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AprobarPausaSuspendeCuotasSinConcluirLaBeca()
    {
        var escenario = new Escenario();
        var pausa = escenario.CrearPausa();
        escenario.Pausas.ObtenerParaActualizarAsync(pausa.Id,
            Arg.Any<CancellationToken>()).Returns(pausa);
        var calendario = CalendarioDesembolso.Programar(escenario.Beca.Id,
            escenario.PeriodoId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario, 100m,
            new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 15),
            [new CuotaProgramada(1, new DateOnly(2026, 12, 1), 100m)],
            escenario.ContextoDominio());
        escenario.Calendarios.ObtenerPorBecaYPeriodoAsync(escenario.Beca.Id,
            escenario.PeriodoId, Arg.Any<CancellationToken>()).Returns(calendario);

        await escenario.Casos.HandleAsync(new EvaluarPausaCommand(pausa.Id, true,
            "Licencia médica aprobada", new DateOnly(2026, 12, 1)));

        Assert.Equal(EstadoBeca.Suspendida, escenario.Beca.Estado);
        Assert.Null(escenario.Beca.FechaConclusionORevocacion);
        Assert.Equal(EstadoDesembolso.Suspendido,
            calendario.ObtenerCuotaVigente(1).Estado);
        Assert.Equal(pausa.Id,
            calendario.ObtenerCuotaVigente(1).PausaAplazamientoId);
    }

    [Fact]
    public async Task ReactivarSinNuevoReporteNoCambiaEstadoNiRegistraMovimiento()
    {
        var escenario = new Escenario();
        var pausa = escenario.CrearPausa();
        pausa.IniciarRevision(escenario.ContextoDominio());
        pausa.Aprobar("Licencia médica aprobada", "Nuevo reporte académico",
            new DateOnly(2026, 12, 1), escenario.ContextoDominio());
        var suspension = escenario.Beca.Suspender(TipoSuspensionBeca.PausaAplazamiento,
            pausa.Motivo, "Nuevo reporte académico", pausa.FechaInicio,
            pausa.FechaRevisionObligatoria, false,
            escenario.ContextoDominio("Licencia médica aprobada"));
        pausa.VincularSuspension(suspension.Id, escenario.ContextoDominio());
        escenario.Pausas.ObtenerParaActualizarAsync(pausa.Id,
            Arg.Any<CancellationToken>()).Returns(pausa);

        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.RecursoNoEncontradoException>(
            () => escenario.Casos.HandleAsync(new ReactivarPausaCommand(
                pausa.Id, Guid.CreateVersion7(), "Reactivar tras evaluación favorable")));

        Assert.Equal(EstadoPausa.AprobadaActiva, pausa.Estado);
        Assert.Equal(EstadoBeca.Suspendida, escenario.Beca.Estado);
        await escenario.Movimientos.DidNotReceive().RegistrarAsync(
            Arg.Any<MovimientoPresupuestoPrograma>(), Arg.Any<CancellationToken>());
        Assert.DoesNotContain(escenario.Outbox.Pendientes,
            evento => evento is BecaReactivadaTrasPausaEvento);
    }

    [Fact]
    public async Task ReactivarConReporteNuevoYEvaluacionFavorableRestauraLaBeca()
    {
        var escenario = new Escenario();
        var pausa = escenario.CrearPausa();
        pausa.IniciarRevision(escenario.ContextoDominio());
        pausa.Aprobar("Licencia médica aprobada", "Nuevo reporte académico",
            new DateOnly(2026, 12, 1), escenario.ContextoDominio());
        var suspension = escenario.Beca.Suspender(TipoSuspensionBeca.PausaAplazamiento,
            pausa.Motivo, "Nuevo reporte académico", pausa.FechaInicio,
            pausa.FechaRevisionObligatoria, false,
            escenario.ContextoDominio("Licencia médica aprobada"));
        pausa.VincularSuspension(suspension.Id, escenario.ContextoDominio());
        escenario.Pausas.ObtenerParaActualizarAsync(pausa.Id,
            Arg.Any<CancellationToken>()).Returns(pausa);

        escenario.Reloj.UtcNow = new DateTimeOffset(2026, 11, 20, 12, 0, 0,
            TimeSpan.Zero);
        var contexto = escenario.ContextoDominio();
        var reporte = ReporteAcademico.Registrar(new DatosReporteAcademico(
            escenario.Beca.Id, escenario.PeriodoId, 17m, 5, 0, 2, 20,
            EstadoMatricula.Matriculado, "gs://ascenso/becas/notas.pdf",
            new string('A', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 11, 30)), contexto);
        reporte.IniciarRevision(contexto);
        reporte.Evaluar(new CondicionesPermanencia(15m, 4, 1, 0,
            ConsecuenciaPermanencia.Suspension), contexto);
        reporte.DecidirConsecuencia(true, "Evaluación académica favorable",
            "Continuar con el programa", contexto);
        reporte.ResolverRevision(true, contexto);
        escenario.Reportes.ObtenerPorIdAsync(reporte.Id,
            Arg.Any<CancellationToken>()).Returns(reporte);

        var resultado = await escenario.Casos.HandleAsync(new ReactivarPausaCommand(
            pausa.Id, reporte.Id, "Reactivar tras evaluación favorable"));

        Assert.Equal(suspension.Id, resultado);
        Assert.Equal(EstadoPausa.Reactivada, pausa.Estado);
        Assert.Equal(EstadoBeca.Activa, escenario.Beca.Estado);
        Assert.Equal(reporte.Id, pausa.ReporteAcademicoReactivacionId);
        Assert.Contains(escenario.Outbox.Pendientes,
            evento => evento is BecaReactivadaTrasPausaEvento reactivacion
                && reactivacion.ReporteAcademicoId == reporte.Id);
        await Assert.ThrowsAsync<Ascenso.Becas.Application.Excepciones.ConflictoOperacionException>(
            () => escenario.Casos.HandleAsync(new ReactivarPausaCommand(
                pausa.Id, reporte.Id, "Reactivar tras evaluación favorable")));
        Assert.Single(escenario.Outbox.Pendientes.OfType<BecaReactivadaTrasPausaEvento>());
        await escenario.Movimientos.Received(1).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(movimiento =>
                movimiento.Tipo == TipoMovimientoPresupuestoPrograma.Reanudacion
                && movimiento.ReferenciaId == pausa.Id),
            Arg.Any<CancellationToken>());
    }

    private sealed class Escenario
    {
        public readonly Guid ProgramaId = Guid.CreateVersion7();
        public readonly Guid PeriodoId = Guid.CreateVersion7();
        public readonly Beca Beca;
        public readonly IPausaAplazamientoRepository Pausas =
            Substitute.For<IPausaAplazamientoRepository>();
        public readonly IBecaRepository Becas = Substitute.For<IBecaRepository>();
        public readonly ICalendarioDesembolsoRepository Calendarios =
            Substitute.For<ICalendarioDesembolsoRepository>();
        public readonly IReporteAcademicoRepository Reportes =
            Substitute.For<IReporteAcademicoRepository>();
        public readonly IConfiguracionPausaPrograma Configuracion =
            Substitute.For<IConfiguracionPausaPrograma>();
        public readonly IPeriodosAcademicosClient Periodos =
            Substitute.For<IPeriodosAcademicosClient>();
        public readonly IMovimientoPresupuestoPrograma Movimientos =
            Substitute.For<IMovimientoPresupuestoPrograma>();
        public readonly UnidadDeTrabajoFalsa Unidad = new();
        public readonly ContextoOperacionFalso Contexto = new();
        public readonly RelojFalso Reloj = new();
        public readonly OutboxBecaFalso Outbox = new();
        public readonly CasosUsoPausa Casos;

        public Escenario()
        {
            Beca = DatosAplicacion.CrearBecaActiva(Guid.CreateVersion7(), ProgramaId,
                PeriodoId, Guid.CreateVersion7());
            Becas.ObtenerBecaParaActualizarAsync(Beca.Id,
                Arg.Any<CancellationToken>()).Returns(Beca);
            Configuracion.ObtenerAsync(ProgramaId, PeriodoId, Arg.Any<CancellationToken>())
                .Returns(new ConfiguracionPausaPrograma(2));
            Periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
                .Returns(new ResultadoPeriodoAcademico(PeriodoId, "2026-1",
                    "Periodo vigente", 1, new DateOnly(2026, 3, 1),
                    new DateOnly(2026, 8, 31), "ACTIVO", true));
            Casos = new CasosUsoPausa(Pausas, Becas, Calendarios, Reportes,
                Configuracion, Periodos,
                Substitute.For<IIntencionMovimientoFinancieroStore>(),
                Movimientos, Unidad, Contexto, Reloj, Outbox);
        }

        public DatosSolicitudPausa Datos()
            => new("PAU-2026-001", Beca.Id, TipoPausa.Pausa,
                "Licencia médica temporal", new DateOnly(2026, 11, 15),
                new DateOnly(2026, 12, 15), 1, "gs://ascenso/becas/soporte.pdf",
                new string('A', 64), 1024, "application/pdf");

        public PausaAplazamiento CrearPausa()
            => PausaAplazamiento.Solicitar(Datos(), 2, ContextoDominio());

        public Ascenso.Becas.Domain.Otorgamiento.ValueObjects.ContextoOperacion ContextoDominio(
            string? justificacion = null)
            => new(Contexto.UsuarioId!.Value, Guid.CreateVersion7(),
                Reloj.UtcNow, justificacion);
    }
}
