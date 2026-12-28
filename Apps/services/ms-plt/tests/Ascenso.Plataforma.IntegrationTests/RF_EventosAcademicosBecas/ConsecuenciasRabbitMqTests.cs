using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas.ObjectMothers;
using DotNet.Testcontainers.Builders;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsecuenciasRabbitMqTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task ConsecuenciaConcurrenteConHistorial_YReentregas_EnviaUnSoloCorreoAlTitularPorOperacion()
    {
        await using var rabbit = new ContainerBuilder("rabbitmq:4-management")
            .WithPortBinding(5672, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
            .Build();
        await using var mailpit = new ContainerBuilder("axllent/mailpit:v1.27.8")
            .WithPortBinding(1025, true)
            .WithPortBinding(8025, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025)))
            .Build();
        await Task.WhenAll(rabbit.StartAsync(), mailpit.StartAsync());

        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mensajeria:Habilitada"] = "true",
            ["Mensajeria:Host"] = rabbit.Hostname,
            ["Mensajeria:Puerto"] = rabbit.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture),
            ["Mensajeria:Contrasena"] = "guest",
            ["Smtp:Habilitado"] = "true",
            ["Smtp:Host"] = mailpit.Hostname,
            ["Smtp:Puerto"] = mailpit.GetMappedPublicPort(1025).ToString(CultureInfo.InvariantCulture)
        }).Build();
        var usuario = Guid.CreateVersion7();
        var postulante = Guid.CreateVersion7();
        const string correo = "titular.rf25@example.test";
        var identidad = Substitute.For<IResolvedorUsuarioPostulante>();
        identidad.ResolverPorPostulanteIdAsync(postulante, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(usuario, correo, true));
        await using var proveedor = new ServiceCollection()
            .AddLogging()
            .AgregarAplicacionPlataforma()
            .AgregarInfraestructuraPlataforma(fixture.CadenaConexion, configuracion)
            .Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(EventosAcademicosIntegracionMother.FechaBaseUtc)))
            .Replace(ServiceDescriptor.Singleton(identidad))
            .BuildServiceProvider(true);

        var bus = proveedor.GetRequiredService<IBusControl>();
        await bus.StartAsync();
        try
        {
            foreach (var tipo in new[] { "LLAMADO_ATENCION", "SUSPENSION", "REVOCACION" })
            {
                var beca = Guid.CreateVersion7();
                var correlacion = Guid.CreateVersion7();
                var programa = Guid.CreateVersion7();
                var periodo = Guid.CreateVersion7();
                var consecuencia = EventosAcademicosIntegracionMother.CrearMensajeConsecuencia(
                    Guid.CreateVersion7(), correlacion, Guid.CreateVersion7(), Guid.CreateVersion7(), beca, tipo, postulante);
                var historial = new HechoHistorialBecarioMensaje
                {
                    EventId = Guid.CreateVersion7(),
                    CorrelationId = correlacion,
                    Payload = new HechoHistorialBecarioPayload(postulante, beca, programa, periodo, "BECA", beca,
                        "ACTIVA", tipo == "SUSPENSION" ? "SUSPENDIDA" : "REVOCADA")
                };
                if (tipo == "SUSPENSION")
                {
                    // Este evento vigila el plazo. No equivale a un aviso al becario.
                    await EnviarAsync(bus, "DesembolsosBecaSuspendidos", new DesembolsosBecaSuspendidosMensaje
                    {
                        EventId = Guid.CreateVersion7(),
                        CorrelationId = correlacion,
                        Payload = new SuspensionBecaPayload(beca, Guid.CreateVersion7(), programa, periodo)
                    });
                }

                for (var intento = 0; intento < 2; intento++)
                {
                    await Task.WhenAll(
                        EnviarAsync(bus, "ConsecuenciaPermanenciaAplicada", consecuencia),
                        tipo == "LLAMADO_ATENCION" ? Task.CompletedTask : EnviarAsync(bus, "HechoHistorialBecario", historial));
                }

                await using var db = fixture.CrearContexto();
                var aviso = await db.Notificaciones.SingleAsync(n => n.EntidadId == beca);
                aviso.UsuarioDestinatarioId.Should().Be(usuario);
                aviso.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);
                var total = await db.EventosIntegracionProcesados.CountAsync(e => e.BecaId == beca);
                total.Should().Be(tipo switch { "SUSPENSION" => 3, "REVOCACION" => 2, _ => 1 });
            }

            using var cliente = new HttpClient { BaseAddress = new Uri($"http://{mailpit.Hostname}:{mailpit.GetMappedPublicPort(8025)}") };
            var buzon = await cliente.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            buzon.GetProperty("total").GetInt32().Should().Be(3);
            foreach (var mensaje in buzon.GetProperty("messages").EnumerateArray())
            {
                mensaje.GetProperty("To")[0].GetProperty("Address").GetString().Should().Be(correo);
            }
        }
        finally
        {
            await bus.StopAsync();
        }
    }

    private static async Task EnviarAsync<T>(IBusControl bus, string tipo, T mensaje) where T : class
    {
        var destino = await bus.GetSendEndpoint(new Uri($"exchange:Ascenso.Becas:{tipo}"));
        var id = Guid.CreateVersion7();
        var observador = new ObservadorConsumo(id);
        using var suscripcion = bus.ConnectConsumeObserver(observador);
        await destino.Send(mensaje, c => c.MessageId = id);
        await observador.Finalizado.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }

    private sealed class ObservadorConsumo(Guid messageId) : IConsumeObserver
    {
        public TaskCompletionSource Finalizado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task PostConsume<T>(ConsumeContext<T> context) where T : class
        {
            if (context.MessageId == messageId)
            {
                Finalizado.TrySetResult();
            }

            return Task.CompletedTask;
        }

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class
        {
            if (context.MessageId == messageId)
            {
                Finalizado.TrySetException(exception);
            }

            return Task.CompletedTask;
        }
    }
}
