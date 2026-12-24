using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;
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
/// Verifica con el arnés de MassTransit que MS-AUD reconoce los hitos de seguimiento académico
/// tal como los publica MS-BEC y los proyecta una sola vez en el historial, sin tocar el estado
/// vigente de la beca.
/// </summary>
public sealed class SeguimientoAcademicoConsumidorTests : IAsyncLifetime
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);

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
        servicios.AddScoped<RegistrarHitoAcademicoCommandHandler>();
        servicios.AddMassTransitTestHarness(bus => bus.AddConsumer<SeguimientoAcademicoConsumidor>());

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
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.ReporteAcademicoEntregado>>(),
            MessageUrn.ForTypeString<ReporteAcademicoEntregadoMensaje>());
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.EvaluacionPermanenciaRegistrada>>(),
            MessageUrn.ForTypeString<EvaluacionPermanenciaRegistradaMensaje>());
        Assert.Equal(
            MessageUrn.ForTypeString<ContratoMsBec.EventoIntegracion<ContratoMsBec.ConsecuenciaPermanenciaAplicada>>(),
            MessageUrn.ForTypeString<ConsecuenciaPermanenciaAplicadaMensaje>());
    }

    [Fact]
    public async Task Debe_ProyectarElSeguimiento_Cuando_MsBecPublicaReporteEvaluacionYConsecuencia()
    {
        var reporte = Guid.NewGuid();
        var evaluacion = Guid.NewGuid();
        var periodo = Guid.NewGuid();

        await PublicarYEsperarAsync<ReporteAcademicoEntregadoMensaje>(Sobre(new ContratoMsBec.ReporteAcademicoEntregado(
            reporte, _becaConocida, periodo, new DateOnly(2027, 2, 15), true)));
        await PublicarYEsperarAsync<EvaluacionPermanenciaRegistradaMensaje>(Sobre(new ContratoMsBec.EvaluacionPermanenciaRegistrada(
            evaluacion, reporte, _becaConocida, false, "LLAMADO_ATENCION")));
        await PublicarYEsperarAsync<ConsecuenciaPermanenciaAplicadaMensaje>(Sobre(new ContratoMsBec.ConsecuenciaPermanenciaAplicada(
            evaluacion, reporte, _becaConocida, "LLAMADO_ATENCION")));

        Assert.Equal(
            [HitosSeguimientoAcademico.EstadoEntregado, HitosSeguimientoAcademico.EstadoNoCumpleCondiciones, HitosSeguimientoAcademico.EstadoConsecuenciaAplicada],
            _historial.Eventos.Select(e => e.EstadoNuevo));
        Assert.All(_historial.Eventos, e =>
        {
            Assert.Equal(_becario, e.PostulanteEstudianteId);
            Assert.NotEqual("BECA", e.TipoEntidad);
        });

        var entrega = _historial.Eventos[0];
        Assert.Equal(HitosSeguimientoAcademico.TipoEntidadReporte, entrega.TipoEntidad);
        Assert.Equal(reporte, entrega.EntidadReferenciaId);
        Assert.Equal(periodo, entrega.PeriodoAcademicoId);
        Assert.Equal("ENTREGA_TARDIA", entrega.MotivoJustificado);

        Assert.Equal("CONSECUENCIA_RECOMENDADA_LLAMADO_ATENCION", _historial.Eventos[1].MotivoJustificado);
        Assert.Equal(evaluacion, _historial.Eventos[1].EntidadReferenciaId);

        var consecuencia = _historial.Eventos[2];
        Assert.Equal(HitosSeguimientoAcademico.TipoEntidadEvaluacion, consecuencia.TipoEntidad);
        Assert.Equal(HitosSeguimientoAcademico.EstadoNoCumpleCondiciones, consecuencia.EstadoAnterior);
        Assert.Equal("CONSECUENCIA_LLAMADO_ATENCION", consecuencia.MotivoJustificado);
    }

    [Fact]
    public async Task Debe_ProyectarUnaSolaVez_Cuando_ElHitoSeReentrega()
    {
        var evento = Sobre(new ContratoMsBec.EvaluacionPermanenciaRegistrada(Guid.NewGuid(), Guid.NewGuid(), _becaConocida, true, null));

        await PublicarYEsperarAsync<EvaluacionPermanenciaRegistradaMensaje>(evento);
        await PublicarYEsperarAsync<EvaluacionPermanenciaRegistradaMensaje>(evento);

        var hito = Assert.Single(_historial.Eventos);
        Assert.Equal(HitosSeguimientoAcademico.EstadoCumpleCondiciones, hito.EstadoNuevo);
        Assert.Equal(HitosSeguimientoAcademico.MotivoSinConsecuencia, hito.MotivoJustificado);
    }

    [Fact]
    public async Task Debe_FallarSinProyectar_Cuando_LaBecaAunNoTieneHechos()
    {
        await _arnes.Bus.Publish(Sobre(new ContratoMsBec.ReporteAcademicoEntregado(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 2, 15), false)));

        Assert.True(await _arnes.Published.Any<Fault<ReporteAcademicoEntregadoMensaje>>());
        var falla = _arnes.Published.Select<Fault<ReporteAcademicoEntregadoMensaje>>().First();
        Assert.Contains(
            falla.Context.Message.Exceptions,
            excepcion => excepcion.ExceptionType == typeof(ContextoBecaNoDisponibleException).FullName);
        Assert.Empty(_historial.Eventos);
    }

    [Fact]
    public async Task Debe_RechazarSinReintentar_Cuando_LaConsecuenciaVieneVacia()
    {
        await _arnes.Bus.Publish(Sobre(new ContratoMsBec.ConsecuenciaPermanenciaAplicada(
            Guid.NewGuid(), Guid.NewGuid(), _becaConocida, " ")));

        Assert.True(await _arnes.Published.Any<Fault<ConsecuenciaPermanenciaAplicadaMensaje>>());
        var falla = _arnes.Published.Select<Fault<ConsecuenciaPermanenciaAplicadaMensaje>>().First();
        Assert.Contains(
            falla.Context.Message.Exceptions,
            excepcion => excepcion.ExceptionType == typeof(HechoHistorialInvalidoException).FullName);
        Assert.Empty(_historial.Eventos);
    }

    private async Task PublicarYEsperarAsync<TMensaje>(object evento)
        where TMensaje : class
    {
        var entrega = Guid.NewGuid();
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = entrega);
        Assert.True(await _arnes.GetConsumerHarness<SeguimientoAcademicoConsumidor>().Consumed.Any<TMensaje>(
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
