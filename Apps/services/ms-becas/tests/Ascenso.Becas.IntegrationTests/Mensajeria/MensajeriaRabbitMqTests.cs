using System.Security.Claims;
using System.Text.Json;
using Ascenso.Becas.Api.Contexto;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Renovacion.Eventos;
using Ascenso.Becas.Infrastructure.Adapters.Mensajeria;
using Ascenso.Becas.Infrastructure.Adapters.Persistence;
using Ascenso.Becas.Infrastructure.Dependencias;
using Ascenso.Becas.IntegrationTests.Persistencia;
using FluentAssertions;
using MassTransit;
using Microsoft.AspNetCore.Http;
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

        using var host = CrearHostMensajeria();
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
        using var host = CrearHostMensajeria();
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

    [Fact]
    public async Task SuspensionReanudacionYRevocacionPublicanHistorialYDecisionConElMismoEventId()
    {
        using var host = CrearHostMensajeria();
        await host.StartAsync();
        try
        {
            var fabrica = new ConnectionFactory { HostName = _fixture.RabbitHost, Port = _fixture.RabbitPort };
            await using var conexion = await fabrica.CreateConnectionAsync();
            await using var canal = await conexion.CreateChannelAsync();
            var cola = (await canal.QueueDeclareAsync()).QueueName;
            var historial = NombresMensajeria.IntercambioSalida(nameof(HechoHistorialBecario));
            const string auditoria = "Ascenso.Auditoria:DecisionAuditable";
            var revocacion = NombresMensajeria.IntercambioSalida(nameof(BecaRevocadaDefinitivamente));
            foreach (var intercambio in new[] { historial, auditoria, revocacion })
            {
                await canal.ExchangeDeclareAsync(intercambio, ExchangeType.Fanout, durable: true);
                await canal.QueueBindAsync(cola, intercambio, string.Empty);
            }

            await using var db = _fixture.CrearContexto();
            var (becaId, _) = await CasosUsoCicloVidaBecaTests.CrearBecaYCalendarioAsync(db);
            foreach (var (accion, anterior, nuevo) in new[]
            {
                ("SUSPENSION", "ACTIVA", "SUSPENDIDA"),
                ("REANUDACION", "SUSPENDIDA", "ACTIVA"),
                ("REVOCACION", "ACTIVA", "REVOCADA")
            })
            {
                await using var alcance = host.Services.CreateAsyncScope();
                var http = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim("sub", Guid.CreateVersion7().ToString()),
                        new Claim("roles", "EXIGE_2FA"),
                        new Claim("roles", "DIRECCION"),
                        new Claim("name", "Dirección de prueba")
                    ], "Prueba"))
                };
                // El 2FA administrativo no acredita un consumo OTP de negocio.
                var autorizacionId = Guid.CreateVersion7();
                http.Request.Headers[ContextoOperacionHttp.EncabezadoAutorizacionOtp] = autorizacionId.ToString();
                var esRevocacion = accion == "REVOCACION";
                var casos = CasosUsoCicloVidaBecaTests.CrearCasos(
                    alcance.ServiceProvider.GetRequiredService<BecasDbContext>(),
                    outbox: alcance.ServiceProvider.GetRequiredService<IOutboxBeca>(),
                    contexto: new ContextoOperacionHttp(new HttpContextAccessor { HttpContext = http }));
                if (accion == "SUSPENSION")
                    await casos.HandleAsync(new SuspenderBecaCommand(becaId, TipoSuspensionBeca.Manual,
                        "Suspensión documentada", "Entregar constancia", new DateOnly(2026, 9, 1),
                        null, true, "Suspensión autorizada por coordinación"));
                else if (esRevocacion)
                    await casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(
                        becaId, "Revocación documentada por dirección", "123456"));
                else
                    await casos.HandleAsync(new ReanudarBecaCommand(becaId, "Reactivación autorizada por coordinación"));

                var recibidos = new Dictionary<string, JsonElement>();
                using var espera = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                while (recibidos.Count < (esRevocacion ? 3 : 2))
                {
                    var entrega = await canal.BasicGetAsync(cola, autoAck: true, espera.Token);
                    if (entrega is null)
                    {
                        await Task.Delay(100, espera.Token);
                        continue;
                    }
                    using var documento = JsonDocument.Parse(entrega.Body);
                    var mensaje = documento.RootElement.GetProperty("message");
                    if (mensaje.GetProperty("aggregateId").GetGuid() != becaId)
                        continue;
                    recibidos.Add(entrega.Exchange, mensaje.Clone());
                }

                var hecho = recibidos[historial];
                var decision = recibidos[auditoria];
                Assert.NotEqual(Guid.Empty, hecho.GetProperty("eventId").GetGuid());
                foreach (var campo in new[] { "eventId", "correlationId", "aggregateVersion" })
                    Assert.Equal(hecho.GetProperty(campo).ToString(), decision.GetProperty(campo).ToString());
                var detalle = hecho.GetProperty("payload");
                Assert.Equal("BECA", detalle.GetProperty("tipoEntidad").GetString());
                foreach (var campo in new[] { "postulanteEstudianteId", "programaBecaId", "periodoAcademicoId" })
                    Assert.NotEqual(Guid.Empty, detalle.GetProperty(campo).GetGuid());
                if (esRevocacion)
                {
                    Assert.Equal(autorizacionId, detalle.GetProperty("autorizacionOtpId").GetGuid());
                    Assert.True(detalle.GetProperty("estadoTerminalIrreversible").GetBoolean());
                    var cierre = recibidos[revocacion];
                    Assert.Equal(hecho.GetProperty("correlationId").GetGuid(), cierre.GetProperty("correlationId").GetGuid());
                    var datosCierre = cierre.GetProperty("payload");
                    foreach (var campo in new[] { "becaId", "programaBecaId", "periodoAcademicoId" })
                        Assert.Equal(detalle.GetProperty(campo).GetGuid(), datosCierre.GetProperty(campo).GetGuid());
                    Assert.Equal("REVOCADA", datosCierre.GetProperty("estadoBeca").GetString());
                    Assert.Equal("REVOCACION_DEFINITIVA", datosCierre.GetProperty("tipoCierre").GetString());
                    Assert.False(datosCierre.TryGetProperty("autorizacionOtpId", out _));
                }
                else
                    Assert.False(detalle.TryGetProperty("autorizacionOtpId", out var otp) && otp.ValueKind != JsonValueKind.Null);
                var auditoriaDatos = decision.GetProperty("payload");
                Assert.Equal(accion, auditoriaDatos.GetProperty("tipoAccion").GetString());
                Assert.Equal(esRevocacion, auditoriaDatos.GetProperty("operacionCriticaConOtp").GetBoolean());
                Assert.Equal("DIRECCION", auditoriaDatos.GetProperty("rolAutor").GetString());
                foreach (var mensaje in recibidos.Values)
                {
                    var datos = mensaje.GetProperty("payload");
                    Assert.Equal(becaId, datos.GetProperty("becaId").GetGuid());
                    Assert.DoesNotContain("Entregar constancia", datos.ToString());
                    Assert.DoesNotContain("documentada", datos.ToString());
                    Assert.DoesNotContain("autorizada por", datos.ToString());
                    Assert.False(datos.TryGetProperty("codigoOtp", out _));
                    if (datos.TryGetProperty("tipoCierre", out _))
                        continue;
                    Assert.Equal(anterior, datos.GetProperty("estadoAnterior").GetString());
                    Assert.Equal(nuevo, datos.GetProperty("estadoNuevo").GetString());
                }
            }
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Fact]
    public async Task RenovacionPublicaLosCuatroContratosConIdentidadesSinDatosPersonales()
    {
        using var host = CrearHostMensajeria();
        await host.StartAsync();
        try
        {
            var fabrica = new ConnectionFactory { HostName = _fixture.RabbitHost, Port = _fixture.RabbitPort };
            await using var conexion = await fabrica.CreateConnectionAsync();
            await using var canal = await conexion.CreateChannelAsync();
            var cola = (await canal.QueueDeclareAsync()).QueueName;
            var solicitud = Guid.CreateVersion7();
            var anterior = Guid.CreateVersion7();
            var nueva = Guid.CreateVersion7();
            var cadena = Guid.CreateVersion7();
            var origen = Guid.CreateVersion7();
            var destino = Guid.CreateVersion7();
            var correlacion = Guid.CreateVersion7();
            var fecha = DateTimeOffset.UtcNow;
            var eventos = new Dictionary<string, IDomainEvent>
            {
                [nameof(RenovacionBecaSolicitada)] = new RenovacionBecaSolicitadaEvento(
                    solicitud, anterior, origen, destino, correlacion, fecha),
                [nameof(RenovacionBecaAprobada)] = new RenovacionBecaAprobadaEvento(
                    solicitud, anterior, nueva, cadena, origen, destino, correlacion, fecha),
                [nameof(BecaActivadaNuevoPeriodo)] = new BecaActivadaNuevoPeriodoEvento(
                    nueva, anterior, cadena, destino, correlacion, fecha),
                [nameof(BecaConcluidaPorVencimientoRenovacion)] = new BecaConcluidaPorVencimientoRenovacionEvento(
                    Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), origen, destino, correlacion, fecha)
            };
            await using var alcance = host.Services.CreateAsyncScope();
            var outbox = alcance.ServiceProvider.GetRequiredService<IOutboxBeca>();
            foreach (var (nombre, evento) in eventos)
            {
                var exchange = NombresMensajeria.IntercambioSalida(nombre);
                await canal.ExchangeDeclareAsync(exchange, ExchangeType.Fanout, durable: true);
                await canal.QueueBindAsync(cola, exchange, string.Empty);
                await outbox.EncolarAsync(evento, 1);
            }
            await alcance.ServiceProvider.GetRequiredService<BecasDbContext>().SaveChangesAsync();
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var esperados = eventos.ToDictionary(par => NombresMensajeria.IntercambioSalida(par.Key),
                par => par.Value.EventId);
            while (esperados.Count > 0)
            {
                var entrega = await canal.BasicGetAsync(cola, true, limite.Token);
                if (entrega is null)
                {
                    await Task.Delay(100, limite.Token);
                    continue;
                }
                using var json = JsonDocument.Parse(entrega.Body);
                var mensaje = json.RootElement.GetProperty("message");
                Assert.Equal(correlacion, mensaje.GetProperty("correlationId").GetGuid());
                Assert.True(esperados.Remove(entrega.Exchange, out var id));
                Assert.Equal(id, mensaje.GetProperty("eventId").GetGuid());
                var datos = mensaje.GetProperty("payload");
                Assert.Equal(destino, datos.TryGetProperty("periodoNuevoId", out var periodo)
                    ? periodo.GetGuid() : datos.GetProperty("periodoSolicitadoId").GetGuid());
                Assert.All(datos.EnumerateObject(), campo => Assert.NotEqual(Guid.Empty, campo.Value.GetGuid()));
            }
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private IHost CrearHostMensajeria()
    {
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

        return constructor.Build();
    }

    private static async Task<int> ContarOutboxAsync(BecasDbContext contexto)
        => await contexto.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*)::int AS "Value"
                FROM becas.outbox_message
                """)
            .SingleAsync();
}
