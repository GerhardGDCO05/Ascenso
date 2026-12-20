using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class BecasActivasClientTests
{
    [Fact]
    public async Task Debe_RetornarBecasActivasMapeadas_Cuando_MsBecResponde200ConElementos()
    {
        var postulanteId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        Uri? uriSolicitada = null;

        var json = $$"""
            [
              {
                "becaId": "{{becaId}}",
                "programaBecaId": "{{programaId}}",
                "periodoAcademicoId": "{{periodoId}}",
                "estado": "ACTIVA",
                "modalidadCobertura": "PARCIAL",
                "porcentajeCobertura": 50.0,
                "montoFijoPeriodo": null,
                "moneda": "BOB",
                "permiteAcumulacion": true
              }
            ]
            """;

        var cliente = CrearCliente(req =>
        {
            uriSolicitada = req.RequestUri;
            return RespuestaJson(HttpStatusCode.OK, json);
        });

        var resultado = await cliente.ConsultarActivasAsync(postulanteId, periodoId);

        uriSolicitada?.AbsolutePath.Should().Be("/internal/v1/becas/activas");
        uriSolicitada?.Query.Should().Be($"?postulanteId={postulanteId:D}&periodoId={periodoId:D}");
        resultado.Should().ContainSingle();
        resultado[0].BecaId.Should().Be(becaId);
        resultado[0].ProgramaBecaId.Should().Be(programaId);
        resultado[0].PeriodoAcademicoId.Should().Be(periodoId);
        resultado[0].Estado.Should().Be("ACTIVA");
        resultado[0].ModalidadCobertura.Should().Be(ModalidadCobertura.Parcial);
        resultado[0].PermiteAcumulacion.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RetornarListaVacia_Cuando_MsBecRespondeArregloVacio()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "[]"));

        var resultado = await cliente.ConsultarActivasAsync(Guid.NewGuid(), Guid.NewGuid());

        resultado.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_MsBecRespondeErrorHttp(HttpStatusCode codigo)
    {
        var cliente = CrearCliente(_ => new HttpResponseMessage(codigo));

        var accion = () => cliente.ConsultarActivasAsync(Guid.NewGuid(), Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_OcurreTimeout()
    {
        var cliente = CrearCliente(_ => throw new TaskCanceledException("timeout"));

        var accion = () => cliente.ConsultarActivasAsync(Guid.NewGuid(), Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_JsonEsInvalido()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "no-es-json"));

        var accion = () => cliente.ConsultarActivasAsync(Guid.NewGuid(), Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_UrlBaseEstaVacia()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "[]"), urlBase: "");

        var accion = () => cliente.ConsultarActivasAsync(Guid.NewGuid(), Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Debe_ResolverBorradorRepositoryProgramasClientYBecasActivasClient_DesdeInfraestructuraDI(
        bool usaServiceTokenBecas)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Becas:UrlBase"] = "http://ms-bec.local",
                ["ServiciosExternos:Becas:UsaServiceToken"] = usaServiceTokenBecas ? "true" : "false"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=ascenso_postulaciones;Username=postgres;Password=postgres",
            configuracion);

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        alcance.ServiceProvider.GetRequiredService<IBorradorPostulacionRepository>()
            .Should().BeOfType<BorradorPostulacionRepository>();
        alcance.ServiceProvider.GetRequiredService<IProgramasClient>()
            .Should().BeOfType<ProgramasClient>();
        alcance.ServiceProvider.GetRequiredService<IBecasActivasClient>()
            .Should().BeOfType<BecasActivasClient>();
    }

    private static BecasActivasClient CrearCliente(
        Func<HttpRequestMessage, HttpResponseMessage> responder,
        string urlBase = "http://ms-bec.local")
    {
        var handler = new ManejadorSimulado(responder);
        var httpClient = new HttpClient(handler);
        var opciones = Options.Create(new ServiciosExternosOptions
        {
            Becas = new ServicioExternoEndpointOptions { UrlBase = urlBase }
        });

        return new BecasActivasClient(httpClient, opciones, NullLogger<BecasActivasClient>.Instance);
    }

    private static HttpResponseMessage RespuestaJson(HttpStatusCode status, string json)
        => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class ManejadorSimulado(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
