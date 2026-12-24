using System.Net;
using System.Net.Http.Json;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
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
/// Verifica por API el reporte de impacto (<c>reportes:leer_impacto_donante</c>) y los
/// consentimientos del becario (<c>consentimiento:gestionar_propio</c>), y que el
/// consumidor proyecta los campos nuevos de <see cref="HechoReportable"/> (HU-33A).
/// </summary>
public sealed class ImpactoDonanteApiTests : IDisposable
{
    private static readonly Guid _postulante = Guid.NewGuid();
    private static readonly Guid _beca = Guid.NewGuid();
    private static readonly Guid _donante = Guid.NewGuid();

    private readonly IConsentimientoDatosBecarioRepository _consentimientos = Substitute.For<IConsentimientoDatosBecarioRepository>();
    private readonly IHistorialBecarioLectura _historial = Substitute.For<IHistorialBecarioLectura>();
    private readonly IImpactoDonanteLectura _impacto = Substitute.For<IImpactoDonanteLectura>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly FabricaApiAuditoria _fabrica;

    public ImpactoDonanteApiTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _historial.ObtenerEstadosBecasAsync(_postulante, Arg.Any<CancellationToken>())
            .Returns([new EstadoBecaDto(_postulante, _beca, _beca, Guid.NewGuid(), Guid.NewGuid(), "ACTIVA", DateTimeOffset.UtcNow)]);
        _impacto.ObtenerDatosAsync(_donante, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new DatosImpactoDonante(_donante, [], [], [], []));
        _consentimientos.ObtenerBecasConConsentimientoVigenteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        _fabrica = new FabricaApiAuditoria(servicios =>
        {
            servicios.Replace(ServiceDescriptor.Scoped(_ => _consentimientos));
            servicios.Replace(ServiceDescriptor.Scoped(_ => _historial));
            servicios.Replace(ServiceDescriptor.Scoped(_ => _impacto));
            servicios.Replace(ServiceDescriptor.Scoped(_ => _unitOfWork));
        });
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder403_Cuando_UnBecarioPideElReporteDeImpacto()
    {
        using var cliente = Cliente("BECARIO", "consentimiento:gestionar_propio", _postulante);

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta($"/api/v1/reportes/donantes/{_donante}/impacto"))).StatusCode);
    }

    [Fact]
    public async Task Debe_DevolverElReporte_Cuando_LaFundacionTieneElPermiso()
    {
        var periodo = Guid.NewGuid();
        using var cliente = Cliente("COORDINADOR_PROGRAMA", "reportes:leer_impacto_donante");

        var respuesta = await cliente.GetAsync(Ruta($"/api/v1/reportes/donantes/{_donante}/impacto?periodoId={periodo}"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await _impacto.Received(1).ObtenerDatosAsync(_donante, periodo, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElUsuarioNoTienePostulanteAsociado()
    {
        using var cliente = Cliente("BECARIO", "consentimiento:gestionar_propio");

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta("/api/v1/consentimientos/mios"))).StatusCode);
    }

    [Fact]
    public async Task Debe_Responder201_Cuando_ElBecarioOtorgaConsentimientoParaSuBeca()
    {
        using var cliente = Cliente("BECARIO", "consentimiento:gestionar_propio", _postulante);

        var respuesta = await cliente.PostAsJsonAsync(Ruta("/api/v1/consentimientos"), new { becaId = _beca, donanteId = _donante, alcanceConsentimiento = "Mostrar mi caso" });

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        await _consentimientos.Received(1).AgregarAsync(
            Arg.Is<ConsentimientoDatosBecario>(c => c.PostulanteEstudianteId == _postulante && c.BecaId == _beca),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_LaBecaEsDeOtraPersona()
    {
        using var cliente = Cliente("BECARIO", "consentimiento:gestionar_propio", _postulante);

        var respuesta = await cliente.PostAsJsonAsync(Ruta("/api/v1/consentimientos"), new { becaId = Guid.NewGuid(), donanteId = _donante, alcanceConsentimiento = "x" });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Contains("CONSENTIMIENTO_AJENO", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_Responder204Y409_Cuando_ElBecarioRevocaDosVeces()
    {
        var consentimiento = ConsentimientoDatosBecario.Otorgar(_postulante, _beca, _donante, "alcance", Guid.NewGuid(), DateTimeOffset.UtcNow);
        _consentimientos.ObtenerPorIdAsync(consentimiento.Id, Arg.Any<CancellationToken>()).Returns(consentimiento);
        using var cliente = Cliente("BECARIO", "consentimiento:gestionar_propio", _postulante);
        var ruta = Ruta($"/api/v1/consentimientos/{consentimiento.Id}/revocacion");

        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsync(ruta, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PostAsync(ruta, null)).StatusCode);
    }

    [Fact]
    public async Task Debe_ProyectarDonanteRangoYPromedio_Cuando_LleganLosHechosNuevos()
    {
        var hechos = new List<HechoReporteInstitucional>();
        var repositorio = Substitute.For<IHechoReporteRepository>();
        repositorio.When(r => r.AgregarAsync(Arg.Any<HechoReporteInstitucional>(), Arg.Any<CancellationToken>()))
            .Do(llamada => hechos.Add(llamada.Arg<HechoReporteInstitucional>()));
        var servicios = new ServiceCollection();
        servicios.AddSingleton(repositorio);
        servicios.AddSingleton(_unitOfWork);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<RegistrarHechoReporteCommandHandler>();
        servicios.AddMassTransitTestHarness(bus => bus.AddConsumer<HechoReportableConsumidor>());
        await using var proveedor = servicios.BuildServiceProvider(true);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            await arnes.Bus.Publish(Evento(new HechoReportable("FONDO_DONANTE_ASIGNADO", Guid.NewGuid(), Guid.NewGuid(), null, null, null, null, 900m, "USD", DonanteId: _donante)));
            await arnes.Bus.Publish(Evento(new HechoReportable("BECA_ACTIVADA", Guid.NewGuid(), Guid.NewGuid(), null, null, null, _beca, null, null, RangoIngresoFamiliar: "RANGO_2")));
            await arnes.Bus.Publish(Evento(new HechoReportable("RESULTADO_ACADEMICO_REGISTRADO", Guid.NewGuid(), Guid.NewGuid(), null, null, null, _beca, null, null, PromedioAcademico: 17.25m)));

            var consumidor = arnes.GetConsumerHarness<HechoReportableConsumidor>();
            for (var intento = 0; intento < 50 && hechos.Count < 3; intento++)
            {
                await Task.Delay(100);
            }

            Assert.Equal(3, await consumidor.Consumed.SelectAsync<EventoIntegracion<HechoReportable>>().Count());
            Assert.Contains(hechos, h => h.DonanteId == _donante);
            Assert.Contains(hechos, h => h.RangoIngresoFamiliar == "RANGO_2");
            Assert.Contains(hechos, h => h.PromedioAcademico == 17.25m);
        }
        finally
        {
            await arnes.Stop();
        }
    }

    private static EventoIntegracion<HechoReportable> Evento(HechoReportable hecho)
        => new()
        {
            EventId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-prg",
            AggregateId = Guid.NewGuid(),
            AggregateVersion = 1,
            Payload = hecho,
        };

    private static Uri Ruta(string ruta) => new(ruta, UriKind.Relative);

    private HttpClient Cliente(string roles, string permisos, Guid? postulante = null)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, roles);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        if (postulante is { } id)
        {
            cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPostulante, id.ToString());
        }

        return cliente;
    }
}
