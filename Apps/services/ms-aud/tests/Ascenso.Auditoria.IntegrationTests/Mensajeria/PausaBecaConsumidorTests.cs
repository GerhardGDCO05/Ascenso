using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using ContratoMsBec = Ascenso.Becas.Application.IntegracionEventos;

namespace Ascenso.Auditoria.IntegrationTests.Mensajeria;

/// <summary>
/// Verifica con el arnés de MassTransit que MS-AUD reconoce los hitos de pausa tal como
/// los publica MS-BEC (RF-27) y los proyecta una sola vez en el historial.
/// </summary>
public sealed class PausaBecaConsumidorTests : IAsyncLifetime
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 22, 15, 0, 0, TimeSpan.Zero);

    private readonly HistorialEnMemoria _historial = new();
    private readonly Guid _becaConocida = Guid.NewGuid();
    private readonly Guid _becario = Guid.NewGuid();
    private ServiceProvider _proveedor = null!;
    private ITestHarness _arnes = null!;

    public async Task InitializeAsync()
    {
        _historial.Contextos[_becaConocida] = new ContextoBecaHistorial(_becario, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var servicios = new ServiceCollection();
        servicios.AddSingleton<IEventoHistorialBecarioRepository>(_historial);
        servicios.AddSingleton<IUnitOfWork>(_historial);
        servicios.AddSingleton<IContextoBecaHistorial>(_historial);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<RegistrarHechoHistorialCommandHandler>();
        servicios.AddScoped<RegistrarHitoPausaCommandHandler>();
        servicios.AddMassTransitTestHarness(bus => bus.AddConsumer<PausaBecaConsumidor>());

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
    public void Debe_UsarLosTiposDeMensajeDeMsBec_Cuando_SeDeclaranLosContratosLocales()
    {
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.PausaBecaSolicitada>>(),
            MessageUrn.ForTypeString<PausaBecaSolicitadaMensaje>());
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.PausaBecaAprobada>>(),
            MessageUrn.ForTypeString<PausaBecaAprobadaMensaje>());
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.BecaReactivadaTrasPausa>>(),
            MessageUrn.ForTypeString<BecaReactivadaTrasPausaMensaje>());
    }

    [Fact]
    public async Task Debe_ProyectarElCicloDeLaPausa_Cuando_MsBecPublicaSolicitudAprobacionYReactivacion()
    {
        var pausa = Guid.NewGuid();

        await PublicarYEsperarAsync<PausaBecaSolicitadaMensaje>(Sobre(new ContratoMsBec.PausaBecaSolicitada(
            pausa, _becaConocida, "APLAZAMIENTO", 1, new DateOnly(2027, 1, 10), new DateOnly(2027, 7, 10))));
        await PublicarYEsperarAsync<PausaBecaAprobadaMensaje>(Sobre(new ContratoMsBec.PausaBecaAprobada(
            pausa, _becaConocida, Guid.NewGuid(), new DateOnly(2027, 7, 10))));
        await PublicarYEsperarAsync<BecaReactivadaTrasPausaMensaje>(Sobre(new ContratoMsBec.BecaReactivadaTrasPausa(
            pausa, _becaConocida, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())));

        Assert.Equal(
            [HitosPausaBeca.EstadoSolicitada, HitosPausaBeca.EstadoAprobadaActiva, HitosPausaBeca.EstadoReactivada],
            _historial.Eventos.Select(e => e.EstadoNuevo));
        Assert.All(_historial.Eventos, e =>
        {
            Assert.Equal(_becario, e.PostulanteEstudianteId);
            Assert.Equal(HitosPausaBeca.TipoEntidad, e.TipoEntidad);
            Assert.Equal(pausa, e.EntidadReferenciaId);
        });
        Assert.Equal("SOLICITUD_APLAZAMIENTO", _historial.Eventos[0].MotivoJustificado);
        Assert.Equal(HitosPausaBeca.EstadoAprobadaActiva, _historial.Eventos[2].EstadoAnterior);
    }

    [Fact]
    public async Task Debe_ProyectarUnaSolaVez_Cuando_ElHitoSeReentrega()
    {
        var evento = Sobre(new ContratoMsBec.PausaBecaAprobada(Guid.NewGuid(), _becaConocida, Guid.NewGuid(), new DateOnly(2027, 7, 10)));

        await PublicarYEsperarAsync<PausaBecaAprobadaMensaje>(evento);
        await PublicarYEsperarAsync<PausaBecaAprobadaMensaje>(evento);

        Assert.Single(_historial.Eventos);
    }

    [Fact]
    public async Task Debe_FallarSinProyectar_Cuando_LaBecaAunNoTieneHechos()
    {
        await _arnes.Bus.Publish(Sobre(new ContratoMsBec.PausaBecaAprobada(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 7, 10))));

        Assert.True(await _arnes.Published.Any<Fault<PausaBecaAprobadaMensaje>>());
        var falla = _arnes.Published.Select<Fault<PausaBecaAprobadaMensaje>>().First();
        Assert.Contains(
            falla.Context.Message.Exceptions,
            excepcion => excepcion.ExceptionType == typeof(ContextoBecaNoDisponibleException).FullName);
        Assert.Empty(_historial.Eventos);
    }

    private async Task PublicarYEsperarAsync<TMensaje>(object evento)
        where TMensaje : class
    {
        var entrega = Guid.NewGuid();
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = entrega);
        Assert.True(await _arnes.GetConsumerHarness<PausaBecaConsumidor>().Consumed.Any<TMensaje>(
            mensaje => mensaje.Context.MessageId == entrega));
    }

    private static ContratoMsBec.EventoIntegracion<T> Sobre<T>(T payload)
        => new()
        {
            EventId = Guid.NewGuid(),
            OccurredAt = _fecha,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = Guid.NewGuid(),
            AggregateVersion = 1,
            Payload = payload,
        };

    private sealed class HistorialEnMemoria : IEventoHistorialBecarioRepository, IUnitOfWork, IContextoBecaHistorial
    {
        private readonly List<EventoHistorialBecario> _eventos = [];

        public Dictionary<Guid, ContextoBecaHistorial> Contextos { get; } = [];

        public List<EventoHistorialBecario> Eventos => _eventos;

        public Task<ContextoBecaHistorial?> ObtenerAsync(Guid becaId, CancellationToken cancellationToken = default)
            => Task.FromResult(Contextos.GetValueOrDefault(becaId));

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
