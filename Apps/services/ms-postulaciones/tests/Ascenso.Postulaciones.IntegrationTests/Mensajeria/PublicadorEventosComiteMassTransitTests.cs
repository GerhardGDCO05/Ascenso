using System.Text.Json;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.IntegrationTests.Mensajeria;

// INT-05 / INT-13 / INT-16 (RF-06, RF-08, RF-39 -> RF-31 MS-PLT): Publicación MassTransit de eventos del comité, MessageUrn compartido, MessageId/CorrelationId y resiliencia DEC-08.
public sealed class PublicadorEventosComiteMassTransitTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 18, 15, 30, 0, TimeSpan.Zero);

    // INT-05 (RF-06 -> RF-31): Publica EvaluadoresAsignados en el bus con MessageId = EventId, CorrelationId, MessageUrn compartido y sin PII.
    [Fact]
    public async Task PublicarEvaluadoresAsignados_EnBusMassTransit_PublicaConMessageIdCorrelationIdMessageUrnYSinPii()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosComite, PublicadorEventosComiteMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var convocatoriaId = UuidV7.Nuevo();
            var programaId = UuidV7.Nuevo();
            var asignacion1Id = UuidV7.Nuevo();
            var asignacion2Id = UuidV7.Nuevo();
            var evaluador1Id = UuidV7.Nuevo();
            var evaluador2Id = UuidV7.Nuevo();

            var payload = new EvaluadoresAsignadosAPostulacionPayload
            {
                ConvocatoriaId = convocatoriaId,
                ProgramaBecaId = programaId,
                NombrePrograma = "Comité Beca Ingeniería 2026-II",
                FechaLimiteEvaluacion = new DateOnly(2026, 12, 20),
                Motivo = EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
                Asignaciones =
                [
                    new AsignacionEvaluadorPayload
                    {
                        AsignacionEvaluacionId = asignacion1Id,
                        EvaluadorId = evaluador1Id,
                        CodigoExpediente = "POST-2026-INT05A"
                    },
                    new AsignacionEvaluadorPayload
                    {
                        AsignacionEvaluacionId = asignacion2Id,
                        EvaluadorId = evaluador2Id,
                        CodigoExpediente = "POST-2026-INT05A"
                    }
                ]
            };

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosComite>();
            await publicador.PublicarEvaluadoresAsignadosAsync(payload, CancellationToken.None);

            // Assert
            var publicados = harness.Published
                .Select<EvaluadoresAsignadosAPostulacionMensaje>()
                .ToArray();

            publicados.Should().ContainSingle();
            var contexto = publicados[0].Context;
            var mensaje = contexto.Message;

            mensaje.EventId.Should().NotBeEmpty();
            mensaje.CorrelationId.Should().NotBeEmpty();
            contexto.MessageId.Should().Be(mensaje.EventId);
            contexto.CorrelationId.Should().Be(mensaje.CorrelationId);
            mensaje.OccurredAt.Should().Be(_ahoraUtc);
            mensaje.Producer.Should().Be("ms-postulaciones");
            mensaje.AggregateId.Should().Be(convocatoriaId);
            mensaje.AggregateVersion.Should().Be(1);
            mensaje.Payload.ConvocatoriaId.Should().Be(convocatoriaId);
            mensaje.Payload.ProgramaBecaId.Should().Be(programaId);
            mensaje.Payload.NombrePrograma.Should().Be("Comité Beca Ingeniería 2026-II");
            mensaje.Payload.FechaLimiteEvaluacion.Should().Be(new DateOnly(2026, 12, 20));
            mensaje.Payload.Motivo.Should().Be("ASIGNACION_INICIAL");
            mensaje.Payload.Asignaciones.Should().HaveCount(2);

            MessageUrn.ForTypeString<EvaluadoresAsignadosAPostulacionMensaje>()
                .Should().Be("urn:message:ascenso:comite:evaluadores-asignados");
            MessageTypeCache<EvaluadoresAsignadosAPostulacionMensaje>.MessageTypeNames
                .Should().ContainSingle().Which.Should().Be("urn:message:ascenso:comite:evaluadores-asignados");

            var json = JsonSerializer.Serialize(mensaje);
            json.Should().Contain("\"eventId\"");
            json.Should().Contain("\"fechaLimiteEvaluacion\":\"2026-12-20\"");
            json.Should().Contain("\"codigoExpediente\":\"POST-2026-INT05A\"");
            json.Should().NotContain("ingresoFamiliar");
            json.Should().NotContain("miembrosFamiliares");
            json.Should().NotContain("cedula");
        }
        finally
        {
            await harness.Stop();
        }
    }

    // INT-13 / INT-16 (RF-08, RF-39 -> RF-31): Publica EvaluacionCompletada y AsignacionDesasignadaPorConflicto con MessageId, CorrelationId y MessageUrn idénticos a ms-plt.
    [Fact]
    public async Task PublicarCompletadaYDesasignada_EnBusMassTransit_PublicaConMessageIdCorrelationIdYMessageUrnExactos()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosComite, PublicadorEventosComiteMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var asignacionCompletadaId = UuidV7.Nuevo();
            var evaluadorCompletadaId = UuidV7.Nuevo();
            var asignacionConflictoId = UuidV7.Nuevo();
            var evaluadorConflictoId = UuidV7.Nuevo();

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosComite>();

            await publicador.PublicarEvaluacionCompletadaAsync(
                new EvaluacionCompletadaPayload
                {
                    AsignacionEvaluacionId = asignacionCompletadaId,
                    EvaluadorId = evaluadorCompletadaId
                },
                CancellationToken.None);

            await publicador.PublicarAsignacionDesasignadaPorConflictoAsync(
                new AsignacionEvaluacionDesasignadaPorConflictoPayload
                {
                    AsignacionEvaluacionId = asignacionConflictoId,
                    EvaluadorId = evaluadorConflictoId
                },
                CancellationToken.None);

            // Assert
            var completados = harness.Published.Select<EvaluacionCompletadaMensaje>().ToArray();
            completados.Should().ContainSingle();
            var ctxCompletado = completados[0].Context;
            ctxCompletado.MessageId.Should().Be(ctxCompletado.Message.EventId);
            ctxCompletado.CorrelationId.Should().Be(ctxCompletado.Message.CorrelationId);
            ctxCompletado.Message.Producer.Should().Be("ms-postulaciones");
            ctxCompletado.Message.AggregateId.Should().Be(asignacionCompletadaId);
            ctxCompletado.Message.Payload.AsignacionEvaluacionId.Should().Be(asignacionCompletadaId);
            ctxCompletado.Message.Payload.EvaluadorId.Should().Be(evaluadorCompletadaId);

            var desasignados = harness.Published.Select<AsignacionEvaluacionDesasignadaPorConflictoMensaje>().ToArray();
            desasignados.Should().ContainSingle();
            var ctxDesasignado = desasignados[0].Context;
            ctxDesasignado.MessageId.Should().Be(ctxDesasignado.Message.EventId);
            ctxDesasignado.CorrelationId.Should().Be(ctxDesasignado.Message.CorrelationId);
            ctxDesasignado.Message.Producer.Should().Be("ms-postulaciones");
            ctxDesasignado.Message.AggregateId.Should().Be(asignacionConflictoId);
            ctxDesasignado.Message.Payload.AsignacionEvaluacionId.Should().Be(asignacionConflictoId);
            ctxDesasignado.Message.Payload.EvaluadorId.Should().Be(evaluadorConflictoId);

            MessageUrn.ForTypeString<EvaluacionCompletadaMensaje>()
                .Should().Be("urn:message:ascenso:comite:evaluacion-completada");
            MessageTypeCache<EvaluacionCompletadaMensaje>.MessageTypeNames
                .Should().ContainSingle().Which.Should().Be("urn:message:ascenso:comite:evaluacion-completada");

            MessageUrn.ForTypeString<AsignacionEvaluacionDesasignadaPorConflictoMensaje>()
                .Should().Be("urn:message:ascenso:comite:asignacion-desasignada-conflicto");
            MessageTypeCache<AsignacionEvaluacionDesasignadaPorConflictoMensaje>.MessageTypeNames
                .Should().ContainSingle().Which.Should().Be("urn:message:ascenso:comite:asignacion-desasignada-conflicto");
        }
        finally
        {
            await harness.Stop();
        }
    }

    // DEC-08 (INT-05, INT-13, INT-16): Ante fallo no-cancelación del bus, captura la excepción y registra log estructurado sin lanzar al cliente.
    [Fact]
    public async Task PublicarEventosComite_CuandoBusLanzaExcepcionNoCancelacion_LogueaErrorYSinLanzar()
    {
        // Arrange (Stub de IPublishEndpoint fallando + Spy de ILogger)
        var errorBroker = new InvalidOperationException("RabbitMQ no disponible.");
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<EvaluadoresAsignadosAPostulacionMensaje>(),
                Arg.Any<IPipe<PublishContext<EvaluadoresAsignadosAPostulacionMensaje>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(errorBroker);
        publishEndpoint.Publish(
                Arg.Any<EvaluacionCompletadaMensaje>(),
                Arg.Any<IPipe<PublishContext<EvaluacionCompletadaMensaje>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(errorBroker);
        publishEndpoint.Publish(
                Arg.Any<AsignacionEvaluacionDesasignadaPorConflictoMensaje>(),
                Arg.Any<IPipe<PublishContext<AsignacionEvaluacionDesasignadaPorConflictoMensaje>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(errorBroker);

        var loggerEspia = new LoggerEspia<PublicadorEventosComiteMassTransit>();
        var sut = new PublicadorEventosComiteMassTransit(
            publishEndpoint,
            new FakeTimeProvider(_ahoraUtc),
            loggerEspia);

        // Act
        var accionAsignados = () => sut.PublicarEvaluadoresAsignadosAsync(
            new EvaluadoresAsignadosAPostulacionPayload
            {
                ConvocatoriaId = UuidV7.Nuevo(),
                ProgramaBecaId = UuidV7.Nuevo(),
                NombrePrograma = "Comité Beca",
                FechaLimiteEvaluacion = new DateOnly(2026, 12, 20),
                Asignaciones = []
            });
        var accionCompletada = () => sut.PublicarEvaluacionCompletadaAsync(
            new EvaluacionCompletadaPayload
            {
                AsignacionEvaluacionId = UuidV7.Nuevo(),
                EvaluadorId = UuidV7.Nuevo()
            });
        var accionDesasignada = () => sut.PublicarAsignacionDesasignadaPorConflictoAsync(
            new AsignacionEvaluacionDesasignadaPorConflictoPayload
            {
                AsignacionEvaluacionId = UuidV7.Nuevo(),
                EvaluadorId = UuidV7.Nuevo()
            });

        // Assert
        await accionAsignados.Should().NotThrowAsync();
        await accionCompletada.Should().NotThrowAsync();
        await accionDesasignada.Should().NotThrowAsync();

        loggerEspia.Entradas.Should().HaveCount(3);
        loggerEspia.Entradas.Should().OnlyContain(e =>
            e.Nivel == LogLevel.Error
            && e.EventId.Id == 4302
            && ReferenceEquals(e.Excepcion, errorBroker));
    }

    // DEC-08: La cancelación explícita del CancellationToken sí se propaga.
    [Fact]
    public async Task PublicarEvaluacionCompletada_CuandoTokenEstaCancelado_PropagaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<EvaluacionCompletadaMensaje>(),
                Arg.Any<IPipe<PublishContext<EvaluacionCompletadaMensaje>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var sut = new PublicadorEventosComiteMassTransit(
            publishEndpoint,
            new FakeTimeProvider(_ahoraUtc),
            new LoggerEspia<PublicadorEventosComiteMassTransit>());

        // Act
        var accion = () => sut.PublicarEvaluacionCompletadaAsync(
            new EvaluacionCompletadaPayload
            {
                AsignacionEvaluacionId = UuidV7.Nuevo(),
                EvaluadorId = UuidV7.Nuevo()
            },
            cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // INT-05 / INT-13 / INT-16: Con Mensajeria:Habilitada=false registra PublicadorEventosComiteSinOperacion y ConsultaCodigoExpedientePostulacionRepository.
    [Fact]
    public void RegistroInfraestructura_ConMensajeriaDeshabilitada_RegistraPublicadorComiteSinOperacionYConsultaCodigo()
    {
        // Arrange
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = "false"
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddLogging();

        // Act
        servicios.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto,
            configuracion);

        // Assert
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IPublicadorEventosComite)
            && d.ImplementationType == typeof(PublicadorEventosComiteSinOperacion)
            && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IConsultaCodigoExpedientePostulacion)
            && d.ImplementationType == typeof(ConsultaCodigoExpedientePostulacionRepository)
            && d.Lifetime == ServiceLifetime.Scoped);
    }

    private sealed record EntradaLog(LogLevel Nivel, EventId EventId, Exception? Excepcion, string Mensaje);

    private sealed class LoggerEspia<T> : ILogger<T>
    {
        public List<EntradaLog> Entradas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entradas.Add(new EntradaLog(logLevel, eventId, exception, formatter(state, exception)));
        }
    }
}
