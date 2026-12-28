using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class PeriodoAcademicoClientTests
{
    [Fact]
    public async Task Debe_RetornarPeriodoActual_Cuando_RespuestaEsValida()
    {
        var periodoId = Guid.NewGuid();
        var json = $$"""{"id":"{{periodoId}}","nombre":"2026-II","estado":"VIGENTE"}""";
        var cliente = CrearCliente(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            },
            urlBase: "http://ms-plt.local",
            esDevelopment: false);

        var resultado = await cliente.ObtenerPeriodoActualAsync();

        resultado.Id.Should().Be(periodoId);
        resultado.Nombre.Should().Be("2026-II");
        resultado.Estado.Should().Be(EstadoPeriodoAcademico.Vigente);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_RespuestaEsErrorYSinFallback(HttpStatusCode statusCode)
    {
        var cliente = CrearCliente(
            _ => new HttpResponseMessage(statusCode),
            urlBase: "http://ms-plt.local",
            esDevelopment: false);

        var accion = () => cliente.ObtenerPeriodoActualAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_OcurreTimeout()
    {
        var cliente = CrearCliente(
            _ => throw new TaskCanceledException("Timeout simulado"),
            urlBase: "http://ms-plt.local",
            esDevelopment: false);

        var accion = () => cliente.ObtenerPeriodoActualAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_UsarFallback_Cuando_EsDevelopmentYFallaDependencia()
    {
        var fallbackId = Guid.NewGuid();
        var cliente = CrearCliente(
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            urlBase: "http://ms-plt.local",
            esDevelopment: true,
            fallbackId: fallbackId.ToString());

        var resultado = await cliente.ObtenerPeriodoActualAsync();

        resultado.Id.Should().Be(fallbackId);
        resultado.Estado.Should().Be(EstadoPeriodoAcademico.Vigente);
    }

    [Fact]
    public async Task Debe_IgnorarFallback_Cuando_NoEsDevelopment()
    {
        var cliente = CrearCliente(
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            urlBase: "http://ms-plt.local",
            esDevelopment: false,
            fallbackId: Guid.NewGuid().ToString());

        var accion = () => cliente.ObtenerPeriodoActualAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // S2S MS-POS -> MS-PLT: AgregarInfraestructuraPostulaciones adjunta Authorization: Bearer al HttpClient de IPeriodoAcademicoClient cuando ServiceToken está habilitado.
    [Theory]
    [InlineData("true")]
    [InlineData(null)]
    public async Task RegistroInfraestructura_ConServiceTokenHabilitadoOConfigurado_AdjuntaBearerTokenHaciaMsPlt(
        string? usaServiceTokenExplicito)
    {
        // Arrange
        var periodoId = Guid.Parse("01950000-0000-7000-8000-000000003850");
        var solicitudesKeycloak = 0;
        var encabezadosAutorizacion = new List<string?>();
        var jsonPeriodo = $$"""{"id":"{{periodoId}}","periodoAcademicoId":"{{periodoId}}","codigo":"2026-2","nombre":"Segundo Semestre 2026","ordenSecuencia":2,"fechaInicio":"2026-07-01","fechaFin":"2026-12-20","estado":"VIGENTE","esActual":true}""";

        var valoresConfiguracion = new Dictionary<string, string?>
        {
            ["ServiciosExternos:Plataforma:UrlBase"] = "http://ms-plt.local",
            ["ServiciosExternos:TimeoutSegundos"] = "3",
            ["Keycloak:Authority"] = "https://auth.local/realms/ascenso",
            ["Keycloak:ServiceToken:ClientId"] = "ms-pos-internal",
            ["Keycloak:ServiceToken:ClientSecret"] = "secreto-prueba"
        };

        if (usaServiceTokenExplicito is not null)
        {
            valoresConfiguracion["ServiciosExternos:Plataforma:UsaServiceToken"] = usaServiceTokenExplicito;
        }

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(valoresConfiguracion)
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoPrueba(Environments.Production));
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=postulaciones_test;Username=test;Password=test",
            configuracion);

        servicios.RemoveAll<ServiceTokenProvider>();
        servicios.AddSingleton(proveedor =>
        {
            var opciones = proveedor.GetRequiredService<ServiceTokenOptions>();
            var httpKeycloak = new HttpClient(new DelegatingHandlerFalso(_ =>
            {
                solicitudesKeycloak++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"access_token":"jwt-servicio-ms-plt","expires_in":300,"token_type":"Bearer"}""",
                        Encoding.UTF8,
                        "application/json")
                };
            }));
            return new ServiceTokenProvider(httpKeycloak, opciones);
        });

        servicios.AddHttpClient(nameof(IPeriodoAcademicoClient))
            .ConfigurePrimaryHttpMessageHandler(() => new DelegatingHandlerFalso(solicitud =>
            {
                encabezadosAutorizacion.Add(solicitud.Headers.Authorization?.ToString());
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(jsonPeriodo, Encoding.UTF8, "application/json")
                };
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var alcance = proveedorServicios.CreateAsyncScope();
        var cliente = alcance.ServiceProvider.GetRequiredService<IPeriodoAcademicoClient>();

        // Act
        var resultado = await cliente.ObtenerPeriodoActualAsync();

        // Assert
        solicitudesKeycloak.Should().Be(1);
        encabezadosAutorizacion.Should().Equal("Bearer jwt-servicio-ms-plt");
        resultado.Id.Should().Be(periodoId);
        resultado.Nombre.Should().Be("Segundo Semestre 2026");
        resultado.Estado.Should().Be(EstadoPeriodoAcademico.Vigente);
    }

    // S2S MS-POS -> MS-PLT: Cuando Keycloak:ServiceToken no está configurado o UsaServiceToken=false, omite Authorization sin fallar.
    [Theory]
    [InlineData(null, false)]
    [InlineData("false", true)]
    public async Task RegistroInfraestructura_SinServiceTokenOConBanderaDeshabilitada_OmiteHeaderAuthorization(
        string? usaServiceTokenExplicito,
        bool configurarCredencialesToken)
    {
        // Arrange
        var periodoId = Guid.Parse("01950000-0000-7000-8000-000000003851");
        var encabezadosAutorizacion = new List<string?>();
        var jsonPeriodo = $$"""{"id":"{{periodoId}}","nombre":"2026-2","estado":"VIGENTE"}""";

        var valoresConfiguracion = new Dictionary<string, string?>
        {
            ["ServiciosExternos:Plataforma:UrlBase"] = "http://ms-plt.local",
            ["ServiciosExternos:TimeoutSegundos"] = "3"
        };

        if (usaServiceTokenExplicito is not null)
        {
            valoresConfiguracion["ServiciosExternos:Plataforma:UsaServiceToken"] = usaServiceTokenExplicito;
        }

        if (configurarCredencialesToken)
        {
            valoresConfiguracion["Keycloak:Authority"] = "https://auth.local/realms/ascenso";
            valoresConfiguracion["Keycloak:ServiceToken:ClientId"] = "ms-pos-internal";
            valoresConfiguracion["Keycloak:ServiceToken:ClientSecret"] = "secreto-prueba";
        }

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(valoresConfiguracion)
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoPrueba(Environments.Production));
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=postulaciones_test;Username=test;Password=test",
            configuracion);

        servicios.AddHttpClient(nameof(IPeriodoAcademicoClient))
            .ConfigurePrimaryHttpMessageHandler(() => new DelegatingHandlerFalso(solicitud =>
            {
                encabezadosAutorizacion.Add(solicitud.Headers.Authorization?.ToString());
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(jsonPeriodo, Encoding.UTF8, "application/json")
                };
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var alcance = proveedorServicios.CreateAsyncScope();
        var cliente = alcance.ServiceProvider.GetRequiredService<IPeriodoAcademicoClient>();

        // Act
        var resultado = await cliente.ObtenerPeriodoActualAsync();

        // Assert
        encabezadosAutorizacion.Should().Equal((string?)null);
        resultado.Id.Should().Be(periodoId);
        resultado.Estado.Should().Be(EstadoPeriodoAcademico.Vigente);
    }

    private static PeriodoAcademicoClient CrearCliente(
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        string urlBase,
        bool esDevelopment,
        string fallbackId = "")
    {
        var httpClient = new HttpClient(new DelegatingHandlerFalso(handler));
        var serviciosOptions = Options.Create(new ServiciosExternosOptions
        {
            Plataforma = new ServicioExternoEndpointOptions { UrlBase = urlBase },
            TimeoutSegundos = 3
        });
        var periodoOptions = Options.Create(new PeriodoActualOptions { FallbackId = fallbackId });
        var entorno = new EntornoPrueba(esDevelopment ? Environments.Development : Environments.Production);

        return new PeriodoAcademicoClient(
            httpClient,
            serviciosOptions,
            periodoOptions,
            entorno,
            NullLogger<PeriodoAcademicoClient>.Instance);
    }

    private sealed class DelegatingHandlerFalso : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public DelegatingHandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> handler)
            => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(_handler(request));
    }

    private sealed class EntornoPrueba : IHostEnvironment
    {
        public EntornoPrueba(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
