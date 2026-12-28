using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Trabajos;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using DotNet.Testcontainers.Builders;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using RabbitMQ.Client;

namespace Ascenso.Plataforma.IntegrationTests.RF29_RF30_HitosPostulante;

// RF-21 / RF-30. Base exclusiva para que el barrido real no incluya plazos de otros casos.
public sealed class RevisionSuspensionRabbitMqTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    private const string Suspension = "DesembolsosBecaSuspendidos";
    private const string Reanudacion = "DesembolsosBecaReanudados";
    private const string Aprobacion = "PausaBecaAprobada";
    private const string Reactivacion = "BecaReactivadaTrasPausa";
    private const string Correo = "becario.rf21@example.test";
    private readonly Guid _beca = Guid.CreateVersion7();
    private readonly Guid _postulante = Guid.CreateVersion7();
    private readonly Guid _usuario = Guid.CreateVersion7();
    private readonly Guid _programa = Guid.CreateVersion7();
    private readonly Guid _periodo = Guid.CreateVersion7();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 12, 28, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task RevisionSuspension_ConReentregas_AbreRecuerdaYCierraSoloUnaVez()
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

        await using var proveedor = CrearProveedor(configuracion);
        await using var db = fixture.CrearContexto();
        db.ExpedientesDestinatario.Add(ExpedienteDestinatario.Registrar(
            Guid.CreateVersion7(), TipoExpedienteDestinatario.Beca, _beca, _postulante,
            _programa, _periodo, "RF21", UsuarioSistema.Id, _reloj.GetUtcNow()));
        await db.GuardarCambiosAsync();

        var bus = proveedor.GetRequiredService<IBusControl>();
        await bus.StartAsync();
        try
        {
            var fabrica = new ConnectionFactory { HostName = rabbit.Hostname, Port = rabbit.GetMappedPublicPort(5672) };
            await using var conexion = await fabrica.CreateConnectionAsync();
            await using var canal = await conexion.CreateChannelAsync();
            var suspensionId = Guid.CreateVersion7();
            var aperturaId = Guid.CreateVersion7();
            var revision = new DateOnly(2027, 1, 4);

            // Mismo eventId con distintos messageId y, después, misma referencia lógica con otro eventId.
            await EntregarAsync(bus, canal, Suspension, aperturaId, suspensionId, revision);
            await EntregarAsync(bus, canal, Suspension, aperturaId, suspensionId, revision);
            await EntregarAsync(bus, canal, Suspension, Guid.CreateVersion7(), suspensionId, revision);

            (await db.EventosIntegracionProcesados.AsNoTracking().SingleAsync()).Id.Should().Be(aperturaId);
            var plazo = await db.PlazosVigilados.AsNoTracking().SingleAsync();
            plazo.TipoPlazo.Should().Be(TipoPlazoVencimiento.RevisionSuspension);
            plazo.ReferenciaId.Should().Be(suspensionId);
            plazo.UsuarioDestinatarioId.Should().Be(_usuario).And.NotBe(_postulante);
            plazo.FechaLimite.Should().Be(revision);
            plazo.Cumplido.Should().BeFalse();

            await using var alcance = proveedor.CreateAsyncScope();
            var job = alcance.ServiceProvider.GetRequiredService<EnviarRecordatoriosPreventivosJob>();
            (await job.EjecutarAsync()).Enviados.Should().Be(1);
            (await job.EjecutarAsync()).Enviados.Should().Be(0);

            var cierreId = Guid.CreateVersion7();
            await EntregarAsync(bus, canal, Reanudacion, cierreId, suspensionId);
            await EntregarAsync(bus, canal, Reanudacion, cierreId, suspensionId);
            await EntregarAsync(bus, canal, Suspension, Guid.CreateVersion7(), suspensionId, revision);
            (await db.PlazosVigilados.AsNoTracking().SingleAsync()).Cumplido.Should().BeTrue();
            (await db.EventosIntegracionProcesados.CountAsync()).Should().Be(2);

            var indefinida = Guid.CreateVersion7();
            await EntregarAsync(bus, canal, Suspension, Guid.CreateVersion7(), indefinida);
            (await db.PlazosVigilados.AnyAsync(p => p.ReferenciaId == indefinida)).Should().BeFalse();

            // Si el cierre llegó antes, una apertura atrasada tampoco debe dejar un plazo pendiente.
            var desordenada = Guid.CreateVersion7();
            await EntregarAsync(bus, canal, Reanudacion, Guid.CreateVersion7(), desordenada);
            await EntregarAsync(bus, canal, Suspension, Guid.CreateVersion7(), desordenada, revision);
            (await db.PlazosVigilados.AnyAsync(p => !p.Cumplido)).Should().BeFalse();

            _reloj.Avanzar(TimeSpan.FromDays(5));
            (await job.EjecutarAsync()).Enviados.Should().Be(0);
            var registro = await db.RegistrosRecordatorio.SingleAsync();
            registro.DiasAnticipacion.Should().Be(7);
            registro.ReferenciaId.Should().Be(suspensionId);
            var aviso = await db.Notificaciones.SingleAsync();
            aviso.Id.Should().Be(registro.NotificacionId);
            aviso.EntidadId.Should().Be(_beca);
            aviso.UsuarioDestinatarioId.Should().Be(_usuario);
            aviso.UrlAccion.Should().Be("/mis-becas");
            aviso.Mensaje.Should().Contain("suspensión");
            aviso.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

            using var cliente = new HttpClient { BaseAddress = new Uri($"http://{mailpit.Hostname}:{mailpit.GetMappedPublicPort(8025)}") };
            var buzon = await cliente.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            buzon.GetProperty("total").GetInt32().Should().Be(1);
            var correo = buzon.GetProperty("messages")[0];
            correo.GetProperty("To")[0].GetProperty("Address").GetString().Should().Be(Correo);
            correo.GetProperty("Subject").GetString().Should().Be(aviso.Titulo);

            // RF-27: ni la suspensión técnica ni su reanudación gobiernan el plazo de la pausa.
            var pausa = Guid.CreateVersion7();
            var asociada = Guid.CreateVersion7();
            var aprobacion = Guid.CreateVersion7();
            var fecha = revision.AddDays(5);
            await EntregarAsync(bus, canal, Suspension, Guid.CreateVersion7(), asociada);
            await EntregarAsync(bus, canal, Aprobacion, aprobacion, asociada, fecha, pausa);
            await EntregarAsync(bus, canal, Aprobacion, aprobacion, asociada, fecha, pausa);
            await EntregarAsync(bus, canal, Aprobacion, Guid.CreateVersion7(), asociada, fecha, pausa);
            var pendiente = await db.PlazosVigilados.AsNoTracking().SingleAsync(p => !p.Cumplido);
            pendiente.ReferenciaId.Should().Be(pausa);
            pendiente.FechaLimite.Should().Be(fecha);
            pendiente.UsuarioDestinatarioId.Should().Be(_usuario);
            (await job.EjecutarAsync()).Enviados.Should().Be(1);
            (await job.EjecutarAsync()).Enviados.Should().Be(0);
            await EntregarAsync(bus, canal, Reanudacion, Guid.CreateVersion7(), asociada);
            (await db.PlazosVigilados.AnyAsync(p => !p.Cumplido && p.ReferenciaId == pausa)).Should().BeTrue();
            var reactivacion = Guid.CreateVersion7();
            await EntregarAsync(bus, canal, Reactivacion, reactivacion, asociada, null, pausa);
            await EntregarAsync(bus, canal, Reactivacion, reactivacion, asociada, null, pausa);
            await EntregarAsync(bus, canal, Aprobacion, Guid.CreateVersion7(), asociada, fecha, pausa);
            var anticipada = Guid.CreateVersion7();
            var otraSuspension = Guid.CreateVersion7();
            await EntregarAsync(bus, canal, Reactivacion, Guid.CreateVersion7(), otraSuspension, null, anticipada);
            await EntregarAsync(bus, canal, Aprobacion, Guid.CreateVersion7(), otraSuspension, fecha, anticipada);
            (await db.PlazosVigilados.CountAsync()).Should().Be(2);
            (await db.PlazosVigilados.AnyAsync(p => !p.Cumplido)).Should().BeFalse();
            _reloj.Avanzar(TimeSpan.FromDays(5));
            (await job.EjecutarAsync()).Enviados.Should().Be(0);
            (await db.RegistrosRecordatorio.CountAsync(r => r.ReferenciaId == pausa)).Should().Be(1);
            var final = await cliente.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            final.GetProperty("total").GetInt32().Should().Be(2);
        }
        finally
        {
            await bus.StopAsync();
        }
    }

    private ServiceProvider CrearProveedor(IConfiguration configuracion)
    {
        var identidad = Substitute.For<IResolvedorUsuarioPostulante>();
        var usuario = new UsuarioPostulanteResuelto(_usuario, Correo, true);
        identidad.ResolverPorPostulanteIdAsync(_postulante, Arg.Any<CancellationToken>()).Returns(usuario);
        identidad.ResolverPorUsuarioIdAsync(_usuario, Arg.Any<CancellationToken>()).Returns(usuario);
        return new ServiceCollection()
            .AddLogging()
            .AgregarAplicacionPlataforma()
            .AgregarInfraestructuraPlataforma(fixture.CadenaConexion, configuracion)
            .Replace(ServiceDescriptor.Singleton<TimeProvider>(_reloj))
            .Replace(ServiceDescriptor.Singleton(identidad))
            .BuildServiceProvider(true);
    }

    // Se envía el contrato del productor sin reutilizar los DTO ni las rutas del consumidor.
    private async Task EntregarAsync(IBusControl bus, IChannel canal, string tipo, Guid eventId,
        Guid suspensionId, DateOnly? fechaRevisionProgramada = null, Guid? pausaId = null)
    {
        var messageId = Guid.CreateVersion7();
        const string prefijo = "urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:";
        var payload = new Dictionary<string, object?>
        {
            ["becaId"] = _beca,
            ["suspensionId"] = suspensionId,
            ["programaBecaId"] = _programa,
            ["periodoAcademicoId"] = _periodo,
            ["saldoPendiente"] = 1000m
        };
        if (tipo == Suspension)
        {
            payload["fechaRevisionProgramada"] = fechaRevisionProgramada;
        }

        if (pausaId.HasValue)
        {
            payload.Clear();
            payload["pausaId"] = pausaId;
            payload["becaId"] = _beca;
            payload["suspensionId"] = suspensionId;
            if (tipo == Aprobacion)
            {
                payload["fechaRevisionObligatoria"] = fechaRevisionProgramada;
            }
            else
            {
                payload["reporteAcademicoId"] = Guid.CreateVersion7();
                payload["evaluacionPermanenciaId"] = Guid.CreateVersion7();
            }
        }

        var cuerpo = JsonSerializer.SerializeToUtf8Bytes(new
        {
            messageId,
            messageType = new[] { prefijo + tipo + "]]" },
            message = new
            {
                eventId,
                occurredAt = _reloj.GetUtcNow(),
                correlationId = eventId,
                producer = "ms-bec",
                aggregateId = pausaId ?? _beca,
                aggregateVersion = tipo == Suspension ? 2 : 3,
                accionEsperada = tipo switch
                {
                    Suspension => "CONSULTAR_REQUISITOS_REANUDACION",
                    Aprobacion => "CUMPLIR_REQUISITOS_REACTIVACION",
                    _ => "NINGUNA"
                },
                payload
            }
        });
        var observador = new ObservadorConsumo(messageId);
        using var suscripcion = bus.ConnectConsumeObserver(observador);
        await canal.BasicPublishAsync("Ascenso.Becas:" + tipo, string.Empty, true,
            new BasicProperties { ContentType = "application/vnd.masstransit+json" }, cuerpo);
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
