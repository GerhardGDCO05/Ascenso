using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using ContratoMsBec = Ascenso.Becas.Application.IntegracionEventos;

namespace Ascenso.Auditoria.IntegrationTests.Mensajeria;

/// <summary>
/// Verifica con el arnés de MassTransit la proyección de <c>HechoHistorialBecario</c>
/// de MS-BEC en el historial del becario (RF-28), una sola vez por <c>eventId</c>.
/// </summary>
public sealed class HechoHistorialBecarioConsumidorTests : IAsyncLifetime
{
    private readonly HistorialEnMemoria _historial = new();
    private ServiceProvider _proveedor = null!;
    private ITestHarness _arnes = null!;

    public async Task InitializeAsync()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IEventoHistorialBecarioRepository>(_historial);
        servicios.AddSingleton<IUnitOfWork>(_historial);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<RegistrarHechoHistorialCommandHandler>();
        servicios.AddMassTransitTestHarness(bus => bus.AddConsumer<HechoHistorialBecarioConsumidor>());

        _proveedor = servicios.BuildServiceProvider(true);
        _arnes = _proveedor.GetRequiredService<ITestHarness>();
        await _arnes.Start();
    }

    public async Task DisposeAsync()
    {
        await _arnes.Stop();
        await _proveedor.DisposeAsync();
    }

    [Fact]
    public void Debe_UsarElTipoDeMensajeDeMsBec_Cuando_SeDeclaraElContratoLocal()
    {
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.HechoHistorialBecario>>(),
            MessageUrn.ForTypeString<HechoHistorialBecarioMensaje>());
    }

    [Fact]
    public async Task Debe_ProyectarElHecho_Cuando_MsBecPublicaConSuPropioTipo()
    {
        var evento = CrearEventoMsBec();

        await _arnes.Bus.Publish(evento);

        Assert.True(await _arnes.Consumed.Any<HechoHistorialBecarioMensaje>(
            mensaje => mensaje.Context.Message.EventId == evento.EventId));
        var hecho = Assert.Single(_historial.Eventos);
        Assert.Equal(evento.EventId, hecho.EventoOrigenId);
        Assert.Equal(evento.Payload.PostulanteEstudianteId, hecho.PostulanteEstudianteId);
        Assert.Equal(evento.Payload.CadenaBecaId, hecho.CadenaBecaId);
        Assert.Equal("ACTIVA", hecho.EstadoNuevo);
        Assert.Equal(evento.OccurredAt, hecho.FechaHecho);
    }

    [Fact]
    public async Task Debe_ProyectarUnaSolaVez_Cuando_ElHechoSeReentrega()
    {
        var evento = CrearEventoMsBec();

        var primeraEntrega = Guid.NewGuid();
        var segundaEntrega = Guid.NewGuid();
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = primeraEntrega);
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = segundaEntrega);

        var consumidor = _arnes.GetConsumerHarness<HechoHistorialBecarioConsumidor>();
        Assert.True(await consumidor.Consumed.Any<HechoHistorialBecarioMensaje>(
            mensaje => mensaje.Context.MessageId == primeraEntrega));
        Assert.True(await consumidor.Consumed.Any<HechoHistorialBecarioMensaje>(
            mensaje => mensaje.Context.MessageId == segundaEntrega));
        Assert.Single(_historial.Eventos);
    }

    [Fact]
    public async Task Debe_EnviarALaColaDeError_Cuando_ElHechoNoTraeEstadoNuevo()
    {
        var evento = CrearEventoMsBec();
        evento = evento with { Payload = evento.Payload with { EstadoNuevo = " " } };

        await _arnes.Bus.Publish(evento);

        Assert.True(await _arnes.Published.Any<Fault<HechoHistorialBecarioMensaje>>());
        var falla = _arnes.Published.Select<Fault<HechoHistorialBecarioMensaje>>().First();
        Assert.Contains(
            falla.Context.Message.Exceptions,
            excepcion => excepcion.ExceptionType == typeof(HechoHistorialInvalidoException).FullName);
        Assert.Empty(_historial.Eventos);
    }

    private static ContratoMsBec.EventoIntegracion<ContratoMsBec.HechoHistorialBecario> CrearEventoMsBec()
        => new()
        {
            EventId = Guid.NewGuid(),
            OccurredAt = new DateTimeOffset(2026, 12, 18, 15, 0, 0, TimeSpan.Zero),
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = Guid.NewGuid(),
            AggregateVersion = 2,
            Payload = new ContratoMsBec.HechoHistorialBecario(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "BECA",
                Guid.NewGuid(),
                "OTORGADA",
                "ACTIVA",
                Guid.NewGuid(),
                "ACTIVACION_POR_INICIO_DE_PERIODO",
                false,
                null,
                false),
        };

    private sealed class HistorialEnMemoria : IEventoHistorialBecarioRepository, IUnitOfWork
    {
        private readonly List<EventoHistorialBecario> _eventos = [];

        public IReadOnlyList<EventoHistorialBecario> Eventos => _eventos;

        public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
            => Task.FromResult(_eventos.Exists(e => e.EventoOrigenId == eventoOrigenId));

        public Task AgregarAsync(EventoHistorialBecario evento, CancellationToken cancellationToken = default)
        {
            _eventos.Add(evento);
            return Task.CompletedTask;
        }

        public Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
        {
            lock (_eventos)
            {
                return operacion(cancellationToken);
            }
        }
    }
}
