using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class ProgramasClientTests
{
    [Theory]
    [InlineData("TOTAL", ModalidadCobertura.Total, false)]
    [InlineData("PARCIAL", ModalidadCobertura.Parcial, true)]
    [InlineData("MONTO_FIJO", ModalidadCobertura.MontoFijo, false)]
    public async Task Debe_RetornarPoliticaPrograma_Cuando_MsPrgResponde200Valido(
        string modalidadTexto,
        ModalidadCobertura modalidadEsperada,
        bool permiteAcumulacion)
    {
        var programaId = Guid.NewGuid();
        Uri? uriSolicitada = null;

        var json = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": {
                "modalidad": "{{modalidadTexto}}"
              },
              "permiteAcumulacion": {{(permiteAcumulacion ? "true" : "false")}}
            }
            """;

        var cliente = CrearCliente(req =>
        {
            uriSolicitada = req.RequestUri;
            return RespuestaJson(HttpStatusCode.OK, json);
        });

        var resultado = await cliente.ObtenerPoliticaPorIdAsync(programaId);

        uriSolicitada?.AbsolutePath.Should().Be($"/api/v1/programas/{programaId:D}");
        resultado.Should().NotBeNull();
        resultado!.Id.Should().Be(programaId);
        resultado.ModalidadCobertura.Should().Be(modalidadEsperada);
        resultado.PermiteAcumulacion.Should().Be(permiteAcumulacion);
    }

    [Fact]
    public async Task Debe_RetornarNull_Cuando_MsPrgResponde404()
    {
        var cliente = CrearCliente(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var resultado = await cliente.ObtenerPoliticaPorIdAsync(Guid.NewGuid());

        resultado.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_MsPrgRespondeErrorHttp(HttpStatusCode codigo)
    {
        var cliente = CrearCliente(_ => new HttpResponseMessage(codigo));

        var accion = () => cliente.ObtenerPoliticaPorIdAsync(Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_ModalidadEsDesconocida()
    {
        var programaId = Guid.NewGuid();
        var json = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": { "modalidad": "INVALIDA" },
              "permiteAcumulacion": false
            }
            """;

        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, json));

        var accion = () => cliente.ObtenerPoliticaPorIdAsync(programaId);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_JsonEsInvalido()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "{ invalido"));

        var accion = () => cliente.ObtenerPoliticaPorIdAsync(Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_UrlBaseEstaVacia()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "{}"), urlBase: "");

        var accion = () => cliente.ObtenerPoliticaPorIdAsync(Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_OcurreTimeout()
    {
        var cliente = CrearCliente(_ => throw new TaskCanceledException("timeout"));

        var accion = () => cliente.ObtenerPoliticaPorIdAsync(Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static ProgramasClient CrearCliente(
        Func<HttpRequestMessage, HttpResponseMessage> responder,
        string urlBase = "http://ms-prg.local")
    {
        var handler = new ManejadorSimulado(responder);
        var httpClient = new HttpClient(handler);
        var opciones = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = urlBase }
        });

        return new ProgramasClient(httpClient, opciones, NullLogger<ProgramasClient>.Instance);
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
