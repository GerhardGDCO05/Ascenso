using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Infrastructure.Adapters.Mensajeria;
using Ascenso.Becas.Infrastructure.Adapters.Persistence;
using Ascenso.Becas.Infrastructure.Dependencias;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace Ascenso.Becas.IntegrationTests.Mensajeria;

[Collection(ColeccionMensajeria.Nombre)]
public sealed class MensajeriaRabbitMqTests
{
    private readonly MensajeriaFixture _fixture;

    public MensajeriaRabbitMqTests(MensajeriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_PersistirUnEventoSalienteEnOutbox_HastaElCommit()
    {
        var fabricaRabbit = new ConnectionFactory
        {
            HostName = _fixture.RabbitHost,
            Port = _fixture.RabbitPort,
            UserName = "guest",
            Password = "guest"
        };
        await using var conexionRabbit = await fabricaRabbit.CreateConnectionAsync();
        await using var canalRabbit = await conexionRabbit.CreateChannelAsync();
        var cola = $"ms-bec-outbox-test-{Guid.NewGuid():N}";
        var intercambio = NombresMensajeria.IntercambioSalida(nameof(OfertaBecaEmitida));
        await canalRabbit.ExchangeDeclareAsync(intercambio, ExchangeType.Fanout,
            durable: true);
        await canalRabbit.QueueDeclareAsync(cola, durable: false, exclusive: false,
            autoDelete: true);
        await canalRabbit.QueueBindAsync(cola, intercambio, string.Empty);

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = "true",
                ["RabbitMq:Host"] = _fixture.RabbitHost,
                ["RabbitMq:Port"] = _fixture.RabbitPort.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                ["RabbitMq:VirtualHost"] = "/",
                ["RabbitMq:Username"] = "guest",
                ["RabbitMq:Password"] = "guest"
            })
            .Build();

        var constructor = Host.CreateApplicationBuilder();
        constructor.Configuration.AddConfiguration(configuracion);
        constructor.Services.AddLogging();
        constructor.Services.AgregarPersistencia(_fixture.CadenaConexion);
        constructor.Services.AgregarMensajeria(configuracion);
        constructor.Services.AddOptions<MassTransitHostOptions>()
            .Configure(opciones => opciones.WaitUntilStarted = true);

        using var host = constructor.Build();
        await host.StartAsync();

        try
        {
            await using var alcance = host.Services.CreateAsyncScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
            var publicador = alcance.ServiceProvider.GetRequiredService<IOutboxBeca>();
            await using var transaccion = await contexto.Database.BeginTransactionAsync();

            var becaId = Guid.CreateVersion7();
            var evento = new OfertaBecaEmitidaEvento(
                becaId, Guid.CreateVersion7(), Guid.CreateVersion7(),
                Guid.CreateVersion7(), Guid.CreateVersion7(),
                DateTimeOffset.UtcNow.AddDays(15), Guid.CreateVersion7(),
                DateTimeOffset.UtcNow);
            await publicador.EncolarAsync(evento, 1);
            await publicador.EncolarAsync(evento, 1);

            (await ContarOutboxAsync(contexto)).Should().Be(0);
            await contexto.SaveChangesAsync();
            (await ContarOutboxAsync(contexto)).Should().BeGreaterThan(0);
            (await canalRabbit.BasicGetAsync(cola, autoAck: true)).Should().BeNull();
            await transaccion.CommitAsync();

            BasicGetResult? recibido = null;
            var limite = DateTimeOffset.UtcNow.AddSeconds(15);
            while (DateTimeOffset.UtcNow < limite && recibido is null)
            {
                recibido = await canalRabbit.BasicGetAsync(cola, autoAck: true);
                if (recibido is null)
                    await Task.Delay(100);
            }

            recibido.Should().NotBeNull("el Outbox debe entregar al exchange tras el commit");
            using var documento = System.Text.Json.JsonDocument.Parse(recibido!.Body);
            var mensaje = documento.RootElement.GetProperty("message");
            mensaje.GetProperty("eventId").GetGuid().Should().Be(evento.EventId);
            mensaje.GetProperty("correlationId").GetGuid().Should().Be(evento.CorrelationId);
            mensaje.GetProperty("accionEsperada").GetString().Should().Be("RESPONDER_OFERTA");

            BasicGetResult? repetido = null;
            while (DateTimeOffset.UtcNow < limite && repetido is null)
            {
                repetido = await canalRabbit.BasicGetAsync(cola, autoAck: true);
                if (repetido is null)
                    await Task.Delay(100);
            }

            repetido.Should().NotBeNull("una reentrega debe conservar la clave de deduplicación");
            using var documentoRepetido = System.Text.Json.JsonDocument.Parse(repetido!.Body);
            documentoRepetido.RootElement.GetProperty("message")
                .GetProperty("eventId").GetGuid().Should().Be(evento.EventId);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Fact]
    public async Task Debe_EntregarElEventoPendiente_CuandoRabbitMqSeRecupera()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = "true",
                ["RabbitMq:Host"] = _fixture.RabbitHost,
                ["RabbitMq:Port"] = _fixture.RabbitPort.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                ["RabbitMq:Username"] = "guest",
                ["RabbitMq:Password"] = "guest"
            }).Build();
        var constructor = Host.CreateApplicationBuilder();
        constructor.Configuration.AddConfiguration(configuracion);
        constructor.Services.AddLogging();
        constructor.Services.AgregarPersistencia(_fixture.CadenaConexion);
        constructor.Services.AgregarMensajeria(configuracion);
        constructor.Services.AddOptions<MassTransitHostOptions>()
            .Configure(opciones => opciones.WaitUntilStarted = true);
        using var host = constructor.Build();
        await host.StartAsync();

        var fabricaRabbit = new ConnectionFactory
        {
            HostName = _fixture.RabbitHost,
            Port = _fixture.RabbitPort,
            UserName = "guest",
            Password = "guest"
        };
        var cola = $"ms-bec-recuperacion-{Guid.NewGuid():N}";
        await using (var conexion = await fabricaRabbit.CreateConnectionAsync())
        await using (var canal = await conexion.CreateChannelAsync())
        {
            var intercambio = NombresMensajeria.IntercambioSalida(nameof(OfertaBecaEmitida));
            await canal.ExchangeDeclareAsync(intercambio, ExchangeType.Fanout,
                durable: true);
            await canal.QueueDeclareAsync(cola, durable: true, exclusive: false,
                autoDelete: false);
            await canal.QueueBindAsync(cola, intercambio, string.Empty);
        }

        var detenido = false;
        try
        {
            await _fixture.DetenerAplicacionRabbitAsync();
            detenido = true;
            await using (var alcance = host.Services.CreateAsyncScope())
            {
                var contexto = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
                var publicador = alcance.ServiceProvider.GetRequiredService<IPublishEndpoint>();
                await using var transaccion = await contexto.Database.BeginTransactionAsync();
                await publicador.Publish(new EventoIntegracion<OfertaBecaEmitida>
                {
                    EventId = Guid.CreateVersion7(),
                    OccurredAt = DateTimeOffset.UtcNow,
                    CorrelationId = Guid.CreateVersion7(),
                    Producer = "ms-bec",
                    AggregateId = Guid.CreateVersion7(),
                    AggregateVersion = 1,
                    Payload = new OfertaBecaEmitida(Guid.CreateVersion7(),
                        Guid.CreateVersion7(), Guid.CreateVersion7(),
                        Guid.CreateVersion7(), Guid.CreateVersion7(),
                        DateTimeOffset.UtcNow.AddDays(15), "PENDIENTE_RESPUESTA")
                });
                await contexto.SaveChangesAsync();
                await transaccion.CommitAsync();
                (await ContarOutboxAsync(contexto)).Should().BeGreaterThan(0);
            }

            await _fixture.IniciarAplicacionRabbitAsync();
            detenido = false;
            await using var conexionRecuperada = await fabricaRabbit.CreateConnectionAsync();
            await using var canalRecuperado = await conexionRecuperada.CreateChannelAsync();
            BasicGetResult? recibido = null;
            var limite = DateTimeOffset.UtcNow.AddSeconds(30);
            while (DateTimeOffset.UtcNow < limite && recibido is null)
            {
                recibido = await canalRecuperado.BasicGetAsync(cola, autoAck: true);
                if (recibido is null)
                    await Task.Delay(100);
            }
            recibido.Should().NotBeNull("el Outbox debe reenviar tras recuperar RabbitMQ");
            await canalRecuperado.QueueDeleteAsync(cola);
        }
        finally
        {
            if (detenido)
                await _fixture.IniciarAplicacionRabbitAsync();
            await host.StopAsync();
        }
    }

    private static async Task<int> ContarOutboxAsync(BecasDbContext contexto)
        => await contexto.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*)::int AS "Value"
                FROM becas.outbox_message
                """)
            .SingleAsync();
}
