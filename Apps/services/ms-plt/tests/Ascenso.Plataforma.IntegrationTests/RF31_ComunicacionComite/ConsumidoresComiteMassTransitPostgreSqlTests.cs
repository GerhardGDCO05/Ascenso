using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2): Consumidores MassTransit con Idempotent Inbox sobre PostgreSQL real.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsumidoresComiteMassTransitPostgreSqlTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    // HU 31.1 / HU 31.2 (RF-31): Consume los 3 eventos y deduplica un evento repetido por MessageId = eventId.
    [Fact]
    public async Task ConsumidoresComite_AsignacionRepetidaYCumplimientos_DeduplicaPorInboxYActualizaPlazos()
    {
        // Arrange
        var evaluadorId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var asignacion1Id = Guid.CreateVersion7();
        var asignacion2Id = Guid.CreateVersion7();
        var eventoAsignacionId = Guid.CreateVersion7();

        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(evaluadorId, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(evaluadorId, "comite.inbox@ascenso.edu", Activo: true));
        var correosEnviados = new List<string>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Do<string>(dest => correosEnviados.Add(dest)),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var provider = new ServiceCollection()
            .AddLogging()
            .AgregarAplicacionPlataforma()
            .AgregarInfraestructuraPlataforma(fixture.CadenaConexion)
            .Replace(ServiceDescriptor.Scoped(_ => resolvedor))
            .Replace(ServiceDescriptor.Scoped(_ => servicioCorreo))
            .AddMassTransitTestHarness(cfg =>
            {
                cfg.AddConsumer<EvaluadoresAsignadosAPostulacionConsumidor>();
                cfg.AddConsumer<EvaluacionCompletadaConsumidor>();
                cfg.AddConsumer<AsignacionEvaluacionDesasignadaPorConflictoConsumidor>();

                cfg.AddEntityFrameworkOutbox<PlataformaDbContext>(o => o.UsePostgres());
                cfg.AddConfigureEndpointsCallback((contexto, _, endpoint) =>
                {
                    endpoint.UseEntityFrameworkOutbox<PlataformaDbContext>(contexto);
                });
            })
            .BuildServiceProvider(true);

        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var mensajeAsignacion = new EventoIntegracion<EvaluadoresAsignadosAPostulacionPayload>
        {
            EventId = eventoAsignacionId,
            OccurredAt = _fechaBaseUtc,
            CorrelationId = Guid.CreateVersion7(),
            Producer = "ms-postulaciones",
            AggregateId = convocatoriaId,
            Payload = new EvaluadoresAsignadosAPostulacionPayload
            {
                ConvocatoriaId = convocatoriaId,
                ProgramaBecaId = programaId,
                NombrePrograma = "Beca Ingeniería",
                FechaLimiteEvaluacion = new DateOnly(2026, 11, 15),
                Motivo = EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
                Asignaciones =
                [
                    new AsignacionEvaluadorPayload { AsignacionEvaluacionId = asignacion1Id, EvaluadorId = evaluadorId, CodigoExpediente = "EXP-101" },
                    new AsignacionEvaluadorPayload { AsignacionEvaluacionId = asignacion2Id, EvaluadorId = evaluadorId, CodigoExpediente = "EXP-102" }
                ]
            }
        };

        // Act: publicar evento asignación dos veces con el mismo MessageId = eventId
        await harness.Bus.Publish(mensajeAsignacion, ctx => ctx.MessageId = eventoAsignacionId);
        (await harness.Consumed.Any<EventoIntegracion<EvaluadoresAsignadosAPostulacionPayload>>(
            m => m.Context.MessageId == eventoAsignacionId)).Should().BeTrue();

        await harness.Bus.Publish(mensajeAsignacion, ctx => ctx.MessageId = eventoAsignacionId);
        await Task.Delay(250);

        // Act: publicar EvaluacionCompletada sobre asignacion1 y DesasignacionPorConflicto sobre asignacion2
        var eventoCompletadaId = Guid.CreateVersion7();
        await harness.Bus.Publish(
            new EventoIntegracion<EvaluacionCompletadaPayload>
            {
                EventId = eventoCompletadaId,
                OccurredAt = _fechaBaseUtc.AddHours(1),
                CorrelationId = Guid.CreateVersion7(),
                Producer = "ms-postulaciones",
                AggregateId = asignacion1Id,
                Payload = new EvaluacionCompletadaPayload
                {
                    AsignacionEvaluacionId = asignacion1Id,
                    EvaluadorId = evaluadorId
                }
            },
            ctx => ctx.MessageId = eventoCompletadaId);

        var eventoDesasignadaId = Guid.CreateVersion7();
        await harness.Bus.Publish(
            new EventoIntegracion<AsignacionEvaluacionDesasignadaPorConflictoPayload>
            {
                EventId = eventoDesasignadaId,
                OccurredAt = _fechaBaseUtc.AddHours(2),
                CorrelationId = Guid.CreateVersion7(),
                Producer = "ms-postulaciones",
                AggregateId = asignacion2Id,
                Payload = new AsignacionEvaluacionDesasignadaPorConflictoPayload
                {
                    AsignacionEvaluacionId = asignacion2Id,
                    EvaluadorId = evaluadorId
                }
            },
            ctx => ctx.MessageId = eventoDesasignadaId);

        (await harness.Consumed.Any<EventoIntegracion<EvaluacionCompletadaPayload>>(
            m => m.Context.MessageId == eventoCompletadaId)).Should().BeTrue();
        (await harness.Consumed.Any<EventoIntegracion<AsignacionEvaluacionDesasignadaPorConflictoPayload>>(
            m => m.Context.MessageId == eventoDesasignadaId)).Should().BeTrue();

        // Assert
        await using var ctxVerificar = fixture.CrearContexto();
        var notificaciones = await ctxVerificar.Notificaciones
            .AsNoTracking()
            .Where(n => n.UsuarioDestinatarioId == evaluadorId && n.EntidadId == convocatoriaId)
            .ToListAsync();
        var plazos = await ctxVerificar.PlazosVigilados
            .AsNoTracking()
            .Where(p => p.UsuarioDestinatarioId == evaluadorId && p.ConvocatoriaId == convocatoriaId)
            .ToListAsync();

        notificaciones.Should().ContainSingle();
        notificaciones[0].EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);
        correosEnviados.Should().ContainSingle(c => c == "comite.inbox@ascenso.edu");

        plazos.Should().HaveCount(2);
        plazos.Should().OnlyContain(p => p.Cumplido && p.FechaCumplimiento != null);
    }
}
