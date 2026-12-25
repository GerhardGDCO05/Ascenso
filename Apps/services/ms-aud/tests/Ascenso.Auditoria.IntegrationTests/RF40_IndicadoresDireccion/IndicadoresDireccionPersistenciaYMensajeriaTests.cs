using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure;
using Ascenso.Auditoria.Infrastructure.Adapters.Indicadores;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Ascenso.Contratos.Auditoria;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Auditoria.IntegrationTests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1 / C8 / DEC-03): Persistencia real en PostgreSQL (Testcontainers), concurrencia y consumo MassTransit.
[Collection(Rf40PostgreSqlCollection.Nombre)]
public sealed class IndicadoresDireccionPersistenciaYMensajeriaTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionIntegrationMother.FechaBase;
    private readonly PostgreSqlAuditoriaFixture _fixture;

    public IndicadoresDireccionPersistenciaYMensajeriaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 40.1 (RF-40 / C8): Reentregar un evento con el mismo eventId es idempotente y difunde una sola vez.
    [Fact]
    public async Task ConsumirHechoReportable_ConMismoEventIdReenviado_ProyectaYNotificaUnaSolaVez()
    {
        // Arrange (Arnés MassTransit + PostgreSQL real + Mock de notificador)
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        await using var proveedor = CrearProveedorConArnes(notificador);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var programaId = Guid.NewGuid();
            var periodoId = Guid.NewGuid();
            var evento = IndicadoresDireccionIntegrationMother.SobreHechoReportable(
                "POSTULACION_RECIBIDA",
                programaId,
                periodoId,
                postulanteId: Guid.NewGuid());

            // Act
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(arnes, evento);
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(arnes, evento);

            // Assert
            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.PostulantesRecibidos.Should().Be(1);
            indicador.PostulantesActivosCiclo.Should().Be(1);
            await notificador.Received(1).NotificarActualizacionAsync(
                Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                    n.ProgramaBecaId == programaId
                    && n.PeriodoAcademicoId == periodoId
                    && n.TipoEvento == "POSTULACION_RECIBIDA"),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            await arnes.Stop();
        }
    }

    // HU 40.1 (RF-40): BECA_ACTIVADA y HechoHistorialBecario(ACTIVA) sobre la misma beca evitan doble conteo.
    [Fact]
    public async Task ConsumirActivacion_DesdeHechoReportableYHistorialBecario_CuentaUnaSolaActivacion()
    {
        // Arrange
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        await using var proveedor = CrearProveedorConArnes(notificador);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var programaId = Guid.NewGuid();
            var periodoId = Guid.NewGuid();
            var becaId = Guid.NewGuid();
            var postulanteId = Guid.NewGuid();

            // Act
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("POSTULACION_RECIBIDA", programaId, periodoId, postulanteId: postulanteId));
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("POSTULACION_RECIBIDA", programaId, periodoId, postulanteId: Guid.NewGuid()));
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("BECA_ACTIVADA", programaId, periodoId, becaId: becaId));
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "ACTIVA"));

            // Assert
            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.PostulantesRecibidos.Should().Be(2);
            indicador.BecasActivadas.Should().Be(1);
            indicador.TasaAprobacionPorcentaje.Should().Be(50.00m);
        }
        finally
        {
            await arnes.Stop();
        }
    }

    // HU 40.1 (RF-40 / DEC-03): Cierres de oferta sin activación previa quedan excluidos de activadas y de riesgo.
    [Fact]
    public async Task ConsumirCierreOferta_CuandoBecaNuncaFueActivada_CumpleDec03SinAlterarIndicadores()
    {
        // Arrange
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        await using var proveedor = CrearProveedorConArnes(notificador);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var programaId = Guid.NewGuid();
            var periodoId = Guid.NewGuid();
            var becaId = Guid.NewGuid();
            var postulanteId = Guid.NewGuid();

            // Act
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "OTORGADA"));
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "REVOCADA", occurredAt: _fechaBase.AddMinutes(5)));
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("BECA_FINALIZADA", programaId, periodoId, becaId: becaId, occurredAt: _fechaBase.AddMinutes(6)));

            // Assert
            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleOrDefaultAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.Should().BeNull();
            var estadoBeca = await db.EstadosBecaIndicador.AsNoTracking().SingleAsync(e => e.BecaId == becaId);
            estadoBeca.FueActivada.Should().BeFalse();
            estadoBeca.EnRiesgoIncumplimiento.Should().BeFalse();
            await notificador.DidNotReceiveWithAnyArgs().NotificarActualizacionAsync(default!, default);
        }
        finally
        {
            await arnes.Stop();
        }
    }

    // HU 40.1 (RF-40): Riesgo en SUSPENDIDA, regularización fuera de orden, respaldo en historial y cierre terminal.
    [Fact]
    public async Task ConsumirSeguimientoAcademico_ConRespaldoHistorialSuspensionYFueraDeOrden_MantieneRiesgoExacto()
    {
        // Arrange: registrar un hecho previo en audit.evento_historial_becario para validar el respaldo IContextoBecaHistorial.
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        await using var proveedor = CrearProveedorConArnes(notificador);
        await using (var alcanceSeed = proveedor.CreateAsyncScope())
        {
            var registrarHistorial = alcanceSeed.ServiceProvider.GetRequiredService<RegistrarHechoHistorialCommandHandler>();
            await registrarHistorial.HandleAsync(new RegistrarHechoHistorialCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                _fechaBase,
                Guid.NewGuid(),
                postulanteId,
                Guid.NewGuid(),
                becaId,
                programaId,
                periodoId,
                "BECA",
                becaId,
                "OTORGADA",
                "ACTIVA",
                Guid.NewGuid(),
                "ACTIVACION_BECA",
                false,
                null,
                false));
        }

        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            // Act: 1) Reporte tardío antes de activación en esta cola -> usa respaldo IContextoBecaHistorial
            await PublicarYEsperarAsync<ReporteAcademicoEntregadoMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreReporteAcademicoMsBec(becaId, periodoId, entregaTardia: true, occurredAt: _fechaBase.AddMinutes(10)));
            // 2) Activación posterior en esta cola -> suma becas_activadas=1 sin perder el riesgo
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("BECA_ACTIVADA", programaId, periodoId, becaId: becaId, occurredAt: _fechaBase.AddMinutes(11)));
            // 3) Transición a SUSPENDIDA -> conserva riesgo
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "SUSPENDIDA", occurredAt: _fechaBase.AddMinutes(15)));
            // 4) Evaluación favorable obsoleta (T < T_riesgo) -> NO limpia riesgo
            await PublicarYEsperarAsync<EvaluacionPermanenciaRegistradaMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreEvaluacionPermanenciaMsBec(becaId, cumpleCondiciones: true, occurredAt: _fechaBase.AddMinutes(5)));

            int riesgoEnSuspendida;
            await using (var dbMid = _fixture.CrearDbContext())
            {
                riesgoEnSuspendida = (await dbMid.IndicadoresDireccion.AsNoTracking()
                    .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId))
                    .BecariosEnRiesgoIncumplimiento;
            }

            // 5) Evaluación favorable más reciente -> limpia riesgo (0)
            await PublicarYEsperarAsync<EvaluacionPermanenciaRegistradaMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreEvaluacionPermanenciaMsBec(becaId, cumpleCondiciones: true, occurredAt: _fechaBase.AddMinutes(20)));
            // 6) Consecuencia posterior -> vuelve a marcar riesgo (1), luego REVOCADA -> limpia riesgo (0)
            await PublicarYEsperarAsync<ConsecuenciaPermanenciaAplicadaMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreConsecuenciaPermanenciaMsBec(becaId, "SUSPENSION", occurredAt: _fechaBase.AddMinutes(25)));
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "REVOCADA", occurredAt: _fechaBase.AddMinutes(30)));

            // Assert
            riesgoEnSuspendida.Should().Be(1);
            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.BecasActivadas.Should().Be(1);
            indicador.BecariosEnRiesgoIncumplimiento.Should().Be(0);
        }
        finally
        {
            await arnes.Stop();
        }
    }

    // HU 40.1 (RF-40): Presupuestos multi-moneda (USD y VES) se proyectan sin duplicar conteos operativos.
    [Fact]
    public async Task ProyectarYLeerMultiMoneda_SobrePostgreSqlReal_NoDuplicaConteosOperativos()
    {
        // Arrange
        await using var proveedor = CrearProveedorSinArnes(Substitute.For<INotificadorIndicadoresDireccion>());
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();

        // Act
        await using (var alcance = proveedor.CreateAsyncScope())
        {
            var handler = alcance.ServiceProvider.GetRequiredService<ProyectarEventoIndicadorDireccionCommandHandler>();
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoBecaActivada(programaId, periodoId, Guid.NewGuid()));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 1000m, "USD"));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.DesembolsoConfirmado, programaId, periodoId, 400m, "USD"));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.DesembolsoRevertido, programaId, periodoId, 150m, "USD"));
            await handler.HandleAsync(IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 50000m, "VES"));
        }

        await using var alcanceLectura = proveedor.CreateAsyncScope();
        var lectura = alcanceLectura.ServiceProvider.GetRequiredService<IIndicadoresDireccionLectura>();
        var panel = await lectura.ObtenerPanelAsync(new FiltroIndicadoresDireccion(periodoId, programaId, null));

        // Assert
        panel.ResumenGlobal.PostulantesRecibidos.Should().Be(3);
        panel.ResumenGlobal.PostulantesActivosCiclo.Should().Be(3);
        panel.ResumenGlobal.BecasActivadas.Should().Be(1);
        panel.ResumenGlobal.TasaAprobacionPorcentaje.Should().Be(33.33m);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda.Should().HaveCount(2);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[0].Moneda.Should().Be("USD");
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[0].PresupuestoGestionado.Should().Be(1000m);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[0].PresupuestoEjecutado.Should().Be(250m);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[0].PresupuestoDisponible.Should().Be(750m);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[1].Moneda.Should().Be("VES");
        panel.ResumenGlobal.TotalesFinancierosPorMoneda[1].PresupuestoDisponible.Should().Be(50000m);
    }

    // HU 40.1 (RF-40 / C8): Concurrencia real sobre el mismo programa/periodo (eventos nuevos + duplicados concurrentes).
    [Fact]
    public async Task ProyectarConcurrentemente_MismoProgramaYPeriodo_SerializaConAdvisoryLockYAbsorbeDuplicados()
    {
        // Arrange
        await using var proveedor = CrearProveedorSinArnes(Substitute.For<INotificadorIndicadoresDireccion>());
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var eventoDuplicadoId = Guid.NewGuid();
        var comandoDuplicado = IndicadoresDireccionIntegrationMother.ComandoPresupuesto(
            TipoHechoReporte.PresupuestoAsignado,
            programaId,
            periodoId,
            250m,
            "USD",
            eventId: eventoDuplicadoId);

        var comandos = new List<ProyectarEventoIndicadorDireccionCommand>
        {
            comandoDuplicado,
            comandoDuplicado,
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaId, periodoId, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 100m, "USD"),
            IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaId, periodoId, 150m, "USD"),
        };

        // Act
        await Task.WhenAll(comandos.Select(async comando =>
        {
            await using var alcance = proveedor.CreateAsyncScope();
            var handler = alcance.ServiceProvider.GetRequiredService<ProyectarEventoIndicadorDireccionCommandHandler>();
            await handler.HandleAsync(comando, CancellationToken.None);
        }));

        // Assert
        await using var db = _fixture.CrearDbContext();
        var indicador = await db.IndicadoresDireccion.AsNoTracking()
            .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
        var presupuesto = await db.IndicadoresDireccionPresupuesto.AsNoTracking()
            .SingleAsync(p => p.ProgramaBecaId == programaId && p.PeriodoAcademicoId == periodoId && p.Moneda == "USD");
        indicador.PostulantesRecibidos.Should().Be(4);
        presupuesto.PresupuestoGestionado.Should().Be(500m);
        presupuesto.PresupuestoDisponible.Should().Be(500m);
    }

    // HU 40.1 (RF-40): Un fallo del notificador no falla el consumo; una beca inexistente revierte inbox y publica Fault.
    [Fact]
    public async Task ConsumirEventos_AnteFalloDeNotificadorOFaltaDeContexto_ProtegeConsumoYRevierteTransaccion()
    {
        // Arrange (Notificador que lanza excepción)
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        notificador.NotificarActualizacionAsync(Arg.Any<IndicadorDireccionActualizadoNotificacion>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Error simulado SignalR."));
        await using var proveedor = CrearProveedorConArnes(notificador);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var programaId = Guid.NewGuid();
            var periodoId = Guid.NewGuid();
            var eventoValido = IndicadoresDireccionIntegrationMother.SobreHechoReportable(
                "POSTULACION_RECIBIDA", programaId, periodoId, postulanteId: Guid.NewGuid());
            var eventoSinContextoId = Guid.NewGuid();
            var eventoSinContexto = IndicadoresDireccionIntegrationMother.SobreEvaluacionPermanenciaMsBec(
                Guid.NewGuid(), cumpleCondiciones: false, eventId: eventoSinContextoId);
            var eventoTipoDesconocido = IndicadoresDireccionIntegrationMother.SobreHechoReportable(
                "TIPO_DESCONOCIDO", programaId, periodoId);
            var consecuenciaVacia = IndicadoresDireccionIntegrationMother.SobreConsecuenciaPermanenciaMsBec(
                Guid.NewGuid(), " ");

            // Act
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(arnes, eventoValido);
            await arnes.Bus.Publish(eventoSinContexto);
            await arnes.Bus.Publish(eventoTipoDesconocido);
            await arnes.Bus.Publish(consecuenciaVacia);

            // Assert
            (await arnes.Published.Any<Fault<EvaluacionPermanenciaRegistradaMensaje>>()).Should().BeTrue();
            var fallaContexto = arnes.Published.Select<Fault<EvaluacionPermanenciaRegistradaMensaje>>().First();
            fallaContexto.Context.Message.Exceptions.Should().Contain(e => e.ExceptionType == typeof(ContextoBecaNoDisponibleException).FullName);
            (await arnes.Published.Any<Fault<EventoIntegracion<HechoReportable>>>()).Should().BeTrue();
            (await arnes.Published.Any<Fault<ConsecuenciaPermanenciaAplicadaMensaje>>()).Should().BeTrue();

            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.PostulantesRecibidos.Should().Be(1);
            (await db.EventosProcesadosIndicador.AsNoTracking()
                .AnyAsync(e => e.EventoOrigenId == eventoSinContextoId)).Should().BeFalse();
        }
        finally
        {
            await arnes.Stop();
        }
    }

    // HU 40.1 (RF-40): Las restricciones CHECK de PostgreSQL rechazan tasas fuera del rango [0, 100].
    [Fact]
    public async Task BaseDatosPostgreSql_ConTasaMayorACien_RechazaPorCheckConstraint()
    {
        // Arrange
        await using var db = _fixture.CrearDbContext();
        var id = Guid.NewGuid();
        var ahora = _fechaBase;

        // Act
        var accion = () => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO audit.indicador_direccion
                (id, programa_beca_id, periodo_academico_id, postulantes_recibidos, postulantes_activos_ciclo,
                 becas_activadas, tasa_aprobacion_porcentaje, becarios_en_riesgo_incumplimiento,
                 ultima_actualizacion_tiempo_real, fecha_creacion, usuario_creacion_id,
                 fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({id}, {Guid.NewGuid()}, {Guid.NewGuid()}, 1, 1, 2, 101.00, 0, {ahora}, {ahora}, {Guid.NewGuid()}, {ahora}, {Guid.NewGuid()}, 1)
            """);

        // Assert
        var excepcion = await accion.Should().ThrowAsync<PostgresException>();
        excepcion.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    // HU 40.1 (RF-40): El adaptador de respaldo NotificadorIndicadoresDireccionNoOp completa sin error.
    [Fact]
    public async Task NotificadorNoOp_AlNotificarActualizacion_CompletaExitosamente()
    {
        // Arrange
        var noOp = new NotificadorIndicadoresDireccionNoOp();
        var notificacion = new IndicadorDireccionActualizadoNotificacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _fechaBase,
            "POSTULACION_RECIBIDA");

        // Act
        var tarea = noOp.NotificarActualizacionAsync(notificacion, CancellationToken.None);
        await tarea;

        // Assert
        tarea.IsCompletedSuccessfully.Should().BeTrue();
    }

    // HU 40.1 (RF-40): En orden inverso (HechoHistorialBecario(ACTIVA) antes que BECA_ACTIVADA) también evita doble conteo.
    [Fact]
    public async Task ConsumirActivacion_EnOrdenInversoHistorialActivaLuegoBecaActivada_CuentaUnaSolaActivacion()
    {
        // Arrange
        var notificador = Substitute.For<INotificadorIndicadoresDireccion>();
        await using var proveedor = CrearProveedorConArnes(notificador);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var programaId = Guid.NewGuid();
            var periodoId = Guid.NewGuid();
            var becaId = Guid.NewGuid();
            var postulanteId = Guid.NewGuid();

            // Act
            await PublicarYEsperarAsync<HechoHistorialBecarioMensaje>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoHistorialMsBec(becaId, programaId, periodoId, postulanteId, "ACTIVA"));
            await PublicarYEsperarAsync<EventoIntegracion<HechoReportable>>(
                arnes,
                IndicadoresDireccionIntegrationMother.SobreHechoReportable("BECA_ACTIVADA", programaId, periodoId, becaId: becaId));

            // Assert
            await using var db = _fixture.CrearDbContext();
            var indicador = await db.IndicadoresDireccion.AsNoTracking()
                .SingleAsync(i => i.ProgramaBecaId == programaId && i.PeriodoAcademicoId == periodoId);
            indicador.BecasActivadas.Should().Be(1);
            await notificador.Received(1).NotificarActualizacionAsync(
                Arg.Is<IndicadorDireccionActualizadoNotificacion>(n =>
                    n.ProgramaBecaId == programaId
                    && n.PeriodoAcademicoId == periodoId
                    && n.TipoEvento == "HISTORIAL_BECA_ACTIVA"),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            await arnes.Stop();
        }
    }

    private ServiceProvider CrearProveedorSinArnes(INotificadorIndicadoresDireccion notificador)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarPersistenciaAuditoria(_fixture.CadenaConexion, new OpcionesReporteria { ActualizacionHabilitada = false });
        servicios.Replace(ServiceDescriptor.Singleton(notificador));
        servicios.Replace(ServiceDescriptor.Singleton<TimeProvider>(new RelojFijoIntegracion(_fechaBase)));
        return servicios.BuildServiceProvider(true);
    }

    private ServiceProvider CrearProveedorConArnes(INotificadorIndicadoresDireccion notificador)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarPersistenciaAuditoria(_fixture.CadenaConexion, new OpcionesReporteria { ActualizacionHabilitada = false });
        servicios.Replace(ServiceDescriptor.Singleton(notificador));
        servicios.Replace(ServiceDescriptor.Singleton<TimeProvider>(new RelojFijoIntegracion(_fechaBase)));
        servicios.AddMassTransitTestHarness(bus =>
        {
            bus.SetTestTimeouts(
                testTimeout: TimeSpan.FromSeconds(30),
                testInactivityTimeout: TimeSpan.FromSeconds(10));
            bus.AddConsumer<IndicadoresDireccionConsumidor>();
        });
        return servicios.BuildServiceProvider(true);
    }

    private static async Task PublicarYEsperarAsync<TMensaje>(ITestHarness arnes, object evento)
        where TMensaje : class
    {
        var messageId = Guid.NewGuid();
        await arnes.Bus.Publish(evento, ctx => ctx.MessageId = messageId);
        var consumidor = arnes.GetConsumerHarness<IndicadoresDireccionConsumidor>();
        (await consumidor.Consumed.Any<TMensaje>(m => m.Context.MessageId == messageId)).Should().BeTrue();
    }
}
