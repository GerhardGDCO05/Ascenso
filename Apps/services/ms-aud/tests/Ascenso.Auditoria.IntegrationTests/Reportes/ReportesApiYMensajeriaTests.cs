using System.Net;
using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.IntegrationTests.Api;
using Ascenso.Contratos.Auditoria;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica el panel de Dirección por API (permiso <c>reportes:leer_institucional</c>)
/// y el consumo de <see cref="HechoReportable"/> con el arnés de MassTransit (HU-34A).
/// </summary>
public sealed class ReportesApiYMensajeriaTests : IDisposable
{
    private const string Ruta = "/api/v1/reportes/institucional";

    private readonly IReporteInstitucionalLectura _lectura = Substitute.For<IReporteInstitucionalLectura>();
    private readonly FabricaApiAuditoria _fabrica;

    public ReportesApiYMensajeriaTests()
    {
        _lectura.ObtenerPanelAsync(Arg.Any<FiltroPanelInstitucional>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new PanelInstitucionalDto(0, 0, [], [], DateTimeOffset.UtcNow));
        _fabrica = new FabricaApiAuditoria(servicios => servicios.Replace(ServiceDescriptor.Scoped(_ => _lectura)));
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder401_Cuando_NoHayUsuarioAutenticado()
    {
        using var cliente = _fabrica.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(new Uri(Ruta, UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElCoordinadorIntentaVerElPanelDeDireccion()
    {
        using var cliente = CrearCliente("COORDINADOR_PROGRAMA", "historial:leer");

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(new Uri(Ruta, UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Debe_DevolverElPanelConLosFiltros_Cuando_DireccionConsulta()
    {
        var periodo = Guid.NewGuid();
        var carrera = Guid.NewGuid();
        using var cliente = CrearCliente("DIRECCION", "reportes:leer_institucional");

        var respuesta = await cliente.GetAsync(new Uri($"{Ruta}?periodoId={periodo}&carreraId={carrera}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await _lectura.Received(1).ObtenerPanelAsync(
            new FiltroPanelInstitucional(periodo, null, carrera, null), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ProyectarUnaVezYRechazarTiposDesconocidos_Cuando_LleganHechosReportables()
    {
        var repositorio = new RepositorioEnMemoria();
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IHechoReporteRepository>(repositorio);
        servicios.AddSingleton<IUnitOfWork>(repositorio);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<RegistrarHechoReporteCommandHandler>();
        servicios.AddMassTransitTestHarness(bus => bus.AddConsumer<HechoReportableConsumidor>());
        await using var proveedor = servicios.BuildServiceProvider(true);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            var evento = Evento("DESEMBOLSO_CONFIRMADO");
            var primera = Guid.NewGuid();
            var segunda = Guid.NewGuid();
            await arnes.Bus.Publish(evento, contexto => contexto.MessageId = primera);
            await arnes.Bus.Publish(evento, contexto => contexto.MessageId = segunda);
            await arnes.Bus.Publish(Evento("OTRO_TIPO"));

            var consumidor = arnes.GetConsumerHarness<HechoReportableConsumidor>();
            Assert.True(await consumidor.Consumed.Any<EventoIntegracion<HechoReportable>>(m => m.Context.MessageId == primera));
            Assert.True(await consumidor.Consumed.Any<EventoIntegracion<HechoReportable>>(m => m.Context.MessageId == segunda));
            Assert.True(await arnes.Published.Any<Fault<EventoIntegracion<HechoReportable>>>());
            var falla = arnes.Published.Select<Fault<EventoIntegracion<HechoReportable>>>().First();
            Assert.Contains(falla.Context.Message.Exceptions, e => e.ExceptionType == typeof(HechoReporteInvalidoException).FullName);
            var hecho = Assert.Single(repositorio.Hechos);
            Assert.Equal(750m, hecho.Monto);
            Assert.Equal("ms-bec", hecho.MicroservicioOrigen);
        }
        finally
        {
            await arnes.Stop();
        }
    }

    private static EventoIntegracion<HechoReportable> Evento(string tipo)
        => new()
        {
            EventId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = Guid.NewGuid(),
            AggregateVersion = 1,
            Payload = new HechoReportable(tipo, Guid.NewGuid(), Guid.NewGuid(), null, null, null, Guid.NewGuid(), 750m, "USD"),
        };

    private HttpClient CrearCliente(string roles, string permisos)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, roles);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        return cliente;
    }

    private sealed class RepositorioEnMemoria : IHechoReporteRepository, IUnitOfWork
    {
        private readonly List<HechoReporteInstitucional> _hechos = [];

        public IReadOnlyList<HechoReporteInstitucional> Hechos => _hechos;

        public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
            => Task.FromResult(_hechos.Exists(h => h.EventoOrigenId == eventoOrigenId));

        public Task AgregarAsync(HechoReporteInstitucional hecho, CancellationToken cancellationToken = default)
        {
            _hechos.Add(hecho);
            return Task.CompletedTask;
        }

        public Task EjecutarEnTransaccionAsync(Func<CancellationToken, Task> operacion, CancellationToken cancellationToken = default)
        {
            lock (_hechos)
            {
                return operacion(cancellationToken);
            }
        }
    }
}
