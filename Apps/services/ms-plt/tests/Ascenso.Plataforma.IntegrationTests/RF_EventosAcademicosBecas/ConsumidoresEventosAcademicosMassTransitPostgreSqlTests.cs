using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas.ObjectMothers;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas;

// RN-PLT-06 / RN-BEC-05: Consumidores MassTransit de eventos académicos de MS-BEC sobre PostgreSQL real.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsumidoresEventosAcademicosMassTransitPostgreSqlTests(PostgreSqlFixture fixture)
{
    private ServiceProvider CrearProveedorHarness(
        IResolvedorDestinatarioCorreo? resolvedorCorreo = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        TimeProvider? reloj = null,
        IResolvedorUsuarioPostulante? usuarios = null)
    {
        var servicios = new ServiceCollection()
            .AddLogging()
            .AgregarAplicacionPlataforma()
            .AgregarInfraestructuraPlataforma(fixture.CadenaConexion)
            .Replace(ServiceDescriptor.Singleton(reloj ?? new FakeTimeProvider(EventosAcademicosIntegracionMother.FechaBaseUtc)));

        if (resolvedorCorreo is not null)
        {
            servicios.Replace(ServiceDescriptor.Scoped(_ => resolvedorCorreo));
        }

        if (usuarios is not null)
        {
            servicios.Replace(ServiceDescriptor.Scoped(_ => usuarios));
        }

        if (servicioCorreo is not null)
        {
            servicios.Replace(ServiceDescriptor.Scoped(_ => servicioCorreo));
        }

        servicios.Configure<TestHarnessOptions>(o => o.TestInactivityTimeout = TimeSpan.FromSeconds(5));

        servicios.AddMassTransitTestHarness(cfg =>
        {
            cfg.AddConsumer<ReporteAcademicoEntregadoConsumidor>();
            cfg.AddConsumer<AlertaReporteAcademicoTardioConsumidor>();
            cfg.AddConsumer<EvaluacionPermanenciaRegistradaConsumidor>();
            cfg.AddConsumer<ConsecuenciaPermanenciaAplicadaConsumidor>();
            cfg.AddConsumer<HitosBecarioConsumidor>();
        });

        return servicios.BuildServiceProvider(true);
    }

    // Topología MassTransit: los 4 contratos locales declaran exactamente los MessageUrn de MS-BEC.
    [Fact]
    public void ContratosEventosAcademicos_AlResolverMessageUrn_CoincidenExactamenteConMsBec()
    {
        // Act
        var urnReporte = MessageUrn.ForTypeString<ReporteAcademicoEntregadoMensaje>();
        var urnAlerta = MessageUrn.ForTypeString<AlertaReporteAcademicoTardioMensaje>();
        var urnEvaluacion = MessageUrn.ForTypeString<EvaluacionPermanenciaRegistradaMensaje>();
        var urnConsecuencia = MessageUrn.ForTypeString<ConsecuenciaPermanenciaAplicadaMensaje>();

        // Assert
        urnReporte.Should().Be($"urn:message:{RutasMensajeriaEventosAcademicosBecas.UrnReporteAcademicoEntregado}");
        urnAlerta.Should().Be($"urn:message:{RutasMensajeriaEventosAcademicosBecas.UrnAlertaReporteAcademicoTardio}");
        urnEvaluacion.Should().Be($"urn:message:{RutasMensajeriaEventosAcademicosBecas.UrnEvaluacionPermanenciaRegistrada}");
        urnConsecuencia.Should().Be($"urn:message:{RutasMensajeriaEventosAcademicosBecas.UrnConsecuenciaPermanenciaAplicada}");
    }

    // RN-PLT-06: ReporteAcademicoEntregado cierra PlazoVigilado, excluye de recordatorios y deduplica por eventId aunque cambie MessageId.
    [Fact]
    public async Task ReporteAcademicoEntregado_CierraPlazoYExcluyeRecordatoriosYDeduplicaConDistintoMessageId()
    {
        // Arrange
        var becaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var destinatarioId = Guid.CreateVersion7();
        var reporteId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();
        var plazoId = Guid.CreateVersion7();

        await using (var ctxSemilla = fixture.CrearContexto())
        {
            var plazoRepo = new PlazoVigiladoRepository(ctxSemilla);
            await plazoRepo.AgregarAsync(PlazoVigilado.RegistrarReporteAcademico(
                plazoId,
                Guid.CreateVersion7(),
                becaId,
                periodoId,
                programaId,
                destinatarioId,
                EventosAcademicosIntegracionMother.FechaLimiteDefecto,
                UsuarioSistema.Id,
                EventosAcademicosIntegracionMother.FechaBaseUtc.AddDays(-3)));
            await ctxSemilla.GuardarCambiosAsync();
        }

        var resolvedorCorreo = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedorCorreo.ResolverPorUsuarioIdAsync(destinatarioId, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(destinatarioId, "becario.reporte@ascenso.edu", Activo: true));

        var correosEnviados = new List<string>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Do<string>(dest => correosEnviados.Add(dest)),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var provider = CrearProveedorHarness(resolvedorCorreo, servicioCorreo);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var mensaje = EventosAcademicosIntegracionMother.CrearMensajeReporteEntregado(
            eventId,
            correlationId,
            reporteId,
            becaId,
            periodoId,
            postulanteEstudianteId: null);

        var messageId1 = Guid.CreateVersion7();
        var messageId2 = Guid.CreateVersion7();

        // Act: publicar el mismo eventId dos veces con DISTINTO MessageId de transporte
        await harness.Bus.Publish(mensaje, ctx => ctx.MessageId = messageId1);
        (await harness.Consumed.Any<ReporteAcademicoEntregadoMensaje>(m => m.Context.MessageId == messageId1))
            .Should().BeTrue();

        await harness.Bus.Publish(mensaje, ctx => ctx.MessageId = messageId2);
        (await harness.Consumed.Any<ReporteAcademicoEntregadoMensaje>(m => m.Context.MessageId == messageId2))
            .Should().BeTrue();

        // Verificar que EnviarRecordatoriosPreventivosCommandHandler no genera ruido tras el cierre
        using var scopeRecordatorios = provider.CreateScope();
        var recordatoriosHandler = scopeRecordatorios.ServiceProvider
            .GetRequiredService<EnviarRecordatoriosPreventivosCommandHandler>();
        await recordatoriosHandler.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand());

        // Assert
        await using var ctxVerificar = fixture.CrearContexto();
        var plazoCerrado = await ctxVerificar.PlazosVigilados
            .AsNoTracking()
            .SingleAsync(p => p.Id == plazoId);
        plazoCerrado.Cumplido.Should().BeTrue();
        plazoCerrado.FechaCumplimiento.Should().Be(EventosAcademicosIntegracionMother.FechaBaseUtc);

        var pendientesAcademicos = await new PlazoVigiladoRepository(ctxVerificar)
            .ListarPendientesVigentesAsync(TipoPlazoVencimiento.EntregaReporteAcademico, new DateOnly(2026, 12, 20));
        pendientesAcademicos.Should().NotContain(p => p.Id == plazoId);

        var notificaciones = await ctxVerificar.Notificaciones
            .AsNoTracking()
            .Where(n => n.UsuarioDestinatarioId == destinatarioId && n.EntidadId == reporteId)
            .ToListAsync();
        notificaciones.Should().ContainSingle();
        notificaciones[0].TipoHito.Should().Be(TipoHitoNotificacion.ReporteAcademicoEntregado);
        notificaciones[0].EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

        correosEnviados.Should().ContainSingle(c => c == "becario.reporte@ascenso.edu");

        (await ctxVerificar.EventosIntegracionProcesados
            .AsNoTracking()
            .CountAsync(e => e.Id == eventId)).Should().Be(1);
    }

    // RN-BEC-05: AlertaReporteAcademicoTardio resuelve coordinadores activos desde plataforma.asignaciones_roles y envía alertas sin PII.
    [Fact]
    public async Task AlertaReporteAcademicoTardio_EnviaAlertaSoloACoordinadoresActivosDelProgramaSinPii()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var reporteId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        Guid coord1Sub;
        string coord1Email;
        Guid coord2Id;
        string coord2Email;
        Guid coordInactivoSub;

        await using (var ctxSemilla = fixture.CrearContexto())
        {
            (coord1Sub, coord1Email, coord2Id, coord2Email, coordInactivoSub) =
                await EventosAcademicosIntegracionMother.SembrarCoordinadoresEnProgramaAsync(ctxSemilla, programaId);
        }

        var correosEnviados = new List<string>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Do<string>(dest => correosEnviados.Add(dest)),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var provider = CrearProveedorHarness(servicioCorreo: servicioCorreo);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var mensaje = EventosAcademicosIntegracionMother.CrearMensajeAlertaTardia(
            eventId,
            Guid.CreateVersion7(),
            reporteId,
            becaId,
            programaId,
            periodoId);

        // Act
        await harness.Bus.Publish(mensaje);
        (await harness.Consumed.Any<AlertaReporteAcademicoTardioMensaje>(m => m.Context.Message.EventId == eventId))
            .Should().BeTrue();

        // Assert
        await using var ctxVerificar = fixture.CrearContexto();
        var notificaciones = await ctxVerificar.Notificaciones
            .AsNoTracking()
            .Where(n => n.EntidadId == reporteId && n.TipoHito == TipoHitoNotificacion.AlertaReporteAcademicoTardio)
            .ToListAsync();

        notificaciones.Should().HaveCount(2);
        notificaciones.Select(n => n.UsuarioDestinatarioId).Should().BeEquivalentTo([coord1Sub, coord2Id]);
        notificaciones.Should().NotContain(n => n.UsuarioDestinatarioId == coordInactivoSub);
        notificaciones.Should().OnlyContain(n =>
            n.Prioridad == PrioridadNotificacion.Alta
            && n.EstadoEnvio == EstadoEnvioNotificacion.Enviada
            && !n.Mensaje.Contains("cédula", StringComparison.OrdinalIgnoreCase)
            && !n.Mensaje.Contains("calificación", StringComparison.OrdinalIgnoreCase));

        correosEnviados.Should().BeEquivalentTo([coord1Email, coord2Email]);
    }

    // Lector tolerante: EvaluacionPermanenciaRegistrada alerta con ProgramaBecaId, tolera ausencia sin fallar y omite ruido si cumple.
    [Fact]
    public async Task EvaluacionPermanenciaRegistrada_CubreIncumplimientoConYSinProgramaYCumplimiento()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var reporteId = Guid.CreateVersion7();
        var evalConProgramaId = Guid.CreateVersion7();
        var evalSinProgramaId = Guid.CreateVersion7();
        var evalCumpleId = Guid.CreateVersion7();

        Guid coord1Sub;
        Guid coord2Id;
        await using (var ctxSemilla = fixture.CrearContexto())
        {
            (coord1Sub, _, coord2Id, _, _) =
                await EventosAcademicosIntegracionMother.SembrarCoordinadoresEnProgramaAsync(ctxSemilla, programaId);
        }

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        await using var provider = CrearProveedorHarness(servicioCorreo: servicioCorreo);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var eventoConPrograma = Guid.CreateVersion7();
        var eventoSinPrograma = Guid.CreateVersion7();
        var eventoCumple = Guid.CreateVersion7();

        // Act
        await harness.Bus.Publish(EventosAcademicosIntegracionMother.CrearMensajeEvaluacion(
            eventoConPrograma, Guid.CreateVersion7(), evalConProgramaId, reporteId, becaId,
            cumpleCondiciones: false, consecuenciaRecomendada: "SUSPENSION", programaBecaId: programaId));
        await harness.Bus.Publish(EventosAcademicosIntegracionMother.CrearMensajeEvaluacion(
            eventoSinPrograma, Guid.CreateVersion7(), evalSinProgramaId, reporteId, becaId,
            cumpleCondiciones: false, consecuenciaRecomendada: "REVOCACION", programaBecaId: null));
        await harness.Bus.Publish(EventosAcademicosIntegracionMother.CrearMensajeEvaluacion(
            eventoCumple, Guid.CreateVersion7(), evalCumpleId, reporteId, becaId,
            cumpleCondiciones: true, consecuenciaRecomendada: null, programaBecaId: programaId));

        (await harness.Consumed.Any<EvaluacionPermanenciaRegistradaMensaje>(m => m.Context.Message.EventId == eventoConPrograma)).Should().BeTrue();
        (await harness.Consumed.Any<EvaluacionPermanenciaRegistradaMensaje>(m => m.Context.Message.EventId == eventoSinPrograma)).Should().BeTrue();
        (await harness.Consumed.Any<EvaluacionPermanenciaRegistradaMensaje>(m => m.Context.Message.EventId == eventoCumple)).Should().BeTrue();

        // Assert
        harness.Consumed.Select<EvaluacionPermanenciaRegistradaMensaje>()
            .Any(x => x.Exception is not null).Should().BeFalse();

        await using var ctxVerificar = fixture.CrearContexto();
        var notificacionesAlerta = await ctxVerificar.Notificaciones
            .AsNoTracking()
            .Where(n => n.EntidadId == evalConProgramaId)
            .ToListAsync();
        notificacionesAlerta.Should().HaveCount(2);
        notificacionesAlerta.Select(n => n.UsuarioDestinatarioId).Should().BeEquivalentTo([coord1Sub, coord2Id]);
        notificacionesAlerta.Should().OnlyContain(n =>
            n.TipoHito == TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento
            && n.Mensaje.Contains("SUSPENSION", StringComparison.Ordinal));

        (await ctxVerificar.Notificaciones
            .AsNoTracking()
            .AnyAsync(n => n.EntidadId == evalSinProgramaId || n.EntidadId == evalCumpleId))
            .Should().BeFalse();

        (await ctxVerificar.EventosIntegracionProcesados
            .AsNoTracking()
            .CountAsync(e => e.Id == eventoConPrograma || e.Id == eventoSinPrograma || e.Id == eventoCumple))
            .Should().Be(3);
    }

    // Deduplicación por (correlationId, becaId): en SUSPENSION/REVOCACION un segundo evento con distinto eventId no duplica notificación.
    [Fact]
    public async Task ConsecuenciaPermanenciaAplicada_SuspensionORevocacionConMismaCorrelacion_NoDuplicaNotificacion()
    {
        // Arrange
        var becaId = Guid.CreateVersion7();
        var reporteId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();
        var estudianteId = Guid.CreateVersion7();
        var eventId1 = Guid.CreateVersion7();
        var eventId2 = Guid.CreateVersion7();

        var usuarioId = Guid.CreateVersion7();
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorPostulanteIdAsync(estudianteId, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(usuarioId, "becario.consecuencia@ascenso.edu", true));

        var correosEnviados = new List<string>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Do<string>(dest => correosEnviados.Add(dest)),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var provider = CrearProveedorHarness(servicioCorreo: servicioCorreo, usuarios: usuarios);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        // Act: 1.° evento SUSPENSION (registra correlación + notifica) y 2.° evento REVOCACION con mismo (correlationId, becaId) y distinto eventId
        await harness.Bus.Publish(EventosAcademicosIntegracionMother.CrearMensajeConsecuencia(
            eventId1, correlationId, evaluacionId, reporteId, becaId, "SUSPENSION", estudianteId));
        (await harness.Consumed.Any<ConsecuenciaPermanenciaAplicadaMensaje>(m => m.Context.Message.EventId == eventId1))
            .Should().BeTrue();

        await harness.Bus.Publish(EventosAcademicosIntegracionMother.CrearMensajeConsecuencia(
            eventId2, correlationId, evaluacionId, reporteId, becaId, "REVOCACION", estudianteId));
        (await harness.Consumed.Any<ConsecuenciaPermanenciaAplicadaMensaje>(m => m.Context.Message.EventId == eventId2))
            .Should().BeTrue();

        // Assert
        await using var ctxVerificar = fixture.CrearContexto();
        var notificaciones = await ctxVerificar.Notificaciones
            .AsNoTracking()
            .Where(n => n.EntidadId == becaId)
            .ToListAsync();
        notificaciones.Should().ContainSingle();
        notificaciones[0].UsuarioDestinatarioId.Should().Be(usuarioId);
        notificaciones[0].TipoHito.Should().Be(TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada);

        correosEnviados.Should().ContainSingle();

        var eventosPersistidos = await ctxVerificar.EventosIntegracionProcesados
            .AsNoTracking()
            .Where(e => e.Id == eventId1 || e.Id == eventId2)
            .ToListAsync();
        eventosPersistidos.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("SUSPENSION", "SUSPENDIDA", true)]
    [InlineData("SUSPENSION", "SUSPENDIDA", false)]
    [InlineData("REVOCACION", "REVOCADA", true)]
    [InlineData("REVOCACION", "REVOCADA", false)]
    public async Task ConsecuenciaEHistorial_EnAmbosOrdenes_ProyectaYEmiteUnSoloAviso(
        string consecuencia, string estado, bool historialPrimero)
    {
        var beca = Guid.CreateVersion7();
        var postulante = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var correlacion = Guid.CreateVersion7();
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorPostulanteIdAsync(postulante, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(usuario, "titular@example.test", true));
        var correo = Substitute.For<IServicioCorreoElectronico>();
        await using var provider = CrearProveedorHarness(servicioCorreo: correo, usuarios: usuarios);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        var aplicado = EventosAcademicosIntegracionMother.CrearMensajeConsecuencia(
            Guid.CreateVersion7(), correlacion, Guid.CreateVersion7(), Guid.CreateVersion7(), beca, consecuencia, postulante);
        var historial = new HechoHistorialBecarioMensaje
        {
            EventId = Guid.CreateVersion7(),
            CorrelationId = correlacion,
            OccurredAt = EventosAcademicosIntegracionMother.FechaBaseUtc,
            Payload = new HechoHistorialBecarioPayload(postulante, beca, Guid.CreateVersion7(), Guid.CreateVersion7(),
                "BECA", beca, "ACTIVA", estado)
        };

        async Task ConsumirHistorial()
        {
            await harness.Bus.Publish(historial);
            (await harness.Consumed.Any<HechoHistorialBecarioMensaje>(
                m => m.Context.Message.EventId == historial.EventId)).Should().BeTrue();
        }

        async Task ConsumirConsecuencia()
        {
            await harness.Bus.Publish(aplicado);
            (await harness.Consumed.Any<ConsecuenciaPermanenciaAplicadaMensaje>(
                m => m.Context.Message.EventId == aplicado.EventId)).Should().BeTrue();
        }

        if (historialPrimero)
        {
            await ConsumirHistorial();
            await ConsumirConsecuencia();
        }
        else
        {
            await ConsumirConsecuencia();
            await ConsumirHistorial();
        }

        await using var ctx = fixture.CrearContexto();
        var eventos = await ctx.EventosIntegracionProcesados.Where(e => e.BecaId == beca).ToListAsync();
        eventos.Should().HaveCount(2);
        eventos.Should().ContainSingle(e => e.ClaveDeduplicacionCorrelacion != null);
        (await ctx.ExpedientesDestinatario.AnyAsync(e => e.PostulanteId == postulante)).Should().BeTrue();
        var notificaciones = await ctx.Notificaciones.Where(n => n.EntidadId == beca).ToListAsync();
        notificaciones.Should().ContainSingle().Which.UsuarioDestinatarioId.Should().Be(usuario);
        await correo.Received(1).EnviarAsync("titular@example.test", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
