using System.Net;
using System.Text;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

[Collection(nameof(ColeccionWireMock))]
public sealed class PoliticaPausaProgramaClientTests
{
    private readonly Guid _programaId = Guid.CreateVersion7();
    private readonly Guid _periodoId = Guid.CreateVersion7();

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ConsultaPoliticaPorProgramaYPeriodoSinInventarDuracion(int duracion)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet()
                .WithPath($"/internal/v1/programas/{_programaId}/politica-pausa")
                .WithParam("periodoId", _periodoId.ToString())
                .WithHeader("X-Correlation-ID", "prueba-politica"))
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                programaBecaId = _programaId,
                periodoAcademicoId = _periodoId,
                duracionMaximaPausaPeriodos = duracion,
                estado = "ACTIVO"
            }));
        using var http = servidor.CreateClient();
        var correlacion = Substitute.For<ICorrelacionContexto>();
        correlacion.CorrelationId.Returns("prueba-politica");
        var cliente = new PoliticaPausaProgramaClient(http, correlacion);

        var politica = await cliente.ObtenerAsync(_programaId, _periodoId);

        Assert.Equal(duracion, politica?.DuracionMaximaPeriodos);
    }

    [Theory]
    [InlineData("ACTIVO", 2, true)]
    [InlineData("ACTIVO", -1, false)]
    [InlineData("ACTIVO", null, false)]
    [InlineData("CERRADO", 2, false)]
    public async Task RechazaPoliticaInconsistente(string estado, int? duracion, bool otroPeriodo)
    {
        var cliente = CrearCliente(HttpStatusCode.OK, System.Text.Json.JsonSerializer.Serialize(new
        {
            programaBecaId = _programaId,
            periodoAcademicoId = otroPeriodo ? Guid.CreateVersion7() : _periodoId,
            duracionMaximaPausaPeriodos = duracion,
            estado
        }));

        await Assert.ThrowsAsync<ConfiguracionProgramaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{\"codigo\":\"detalle interno no publicable\"}")]
    public async Task NoPropagaContenidoDesconocidoDelProveedor(string cuerpo)
    {
        var cliente = CrearCliente(HttpStatusCode.NotFound, cuerpo);
        var error = await Assert.ThrowsAsync<PoliticaPausaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
        Assert.Equal("POLITICA_PAUSA_NO_ENCONTRADA", error.Codigo);
    }

    [Fact]
    public async Task LeeDuracionOficialYEnviaPeriodoYCorrelacion()
    {
        var cliente = CrearCliente(HttpStatusCode.OK,
            $$"""{"programaBecaId":"{{_programaId}}","periodoAcademicoId":"{{_periodoId}}","duracionMaximaPausaPeriodos":2,"estado":"ACTIVO"}""");

        var configuracion = await cliente.Adaptador.ObtenerAsync(_programaId, _periodoId);

        Assert.Equal(2, configuracion?.DuracionMaximaPeriodos);
        Assert.Equal($"/internal/v1/programas/{_programaId}/politica-pausa?periodoId={_periodoId}",
            cliente.Manejador.Ruta);
        Assert.Equal("correlacion-pausa", cliente.Manejador.Correlacion);
    }

    [Fact]
    public async Task RechazaRespuestaSinDuracionYConIdentidadDistinta()
    {
        var cliente = CrearCliente(HttpStatusCode.OK,
            $$"""{"programaBecaId":"{{Guid.CreateVersion7()}}","periodoAcademicoId":"{{_periodoId}}","estado":"ACTIVO"}""");

        await Assert.ThrowsAsync<ConfiguracionProgramaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
    }

    [Theory]
    [InlineData("CALENDARIO_ACADEMICO_NO_ENCONTRADO")]
    [InlineData("POLITICA_PAUSA_NO_CONFIGURADA")]
    public async Task DistinguePeriodoSinCalendarioDePoliticaAusente(string causa)
    {
        var cliente = CrearCliente(HttpStatusCode.NotFound,
            $$"""{"codigo":"POLITICA_PAUSA_NO_ENCONTRADA","causa":"{{causa}}"}""");
        var error = await Assert.ThrowsAsync<PoliticaPausaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
        Assert.Equal(causa, error.Codigo);
    }

    [Fact]
    public async Task CuatroCeroCuatroConProgramaInactivoExponeCausa()
    {
        var cliente = CrearCliente(HttpStatusCode.NotFound,
            "{\"codigo\":\"PROGRAMA_BECA_INACTIVO\"}");

        var error = await Assert.ThrowsAsync<PoliticaPausaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
        Assert.Equal("PROGRAMA_BECA_INACTIVO", error.Codigo);
    }

    [Fact]
    public async Task CuatroCeroCuatroSinCuerpoUsaCausaSegura()
    {
        var cliente = CrearCliente(HttpStatusCode.NotFound, string.Empty);

        var error = await Assert.ThrowsAsync<PoliticaPausaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
        Assert.Equal("POLITICA_PAUSA_NO_ENCONTRADA", error.Codigo);
    }

    [Fact]
    public async Task ErrorDeMsPrgSeExponeComoDependenciaNoDisponible()
    {
        var cliente = CrearCliente(HttpStatusCode.ServiceUnavailable, string.Empty);

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            cliente.Adaptador.ObtenerAsync(_programaId, _periodoId));
    }

    private static (PoliticaPausaProgramaClient Adaptador, RespuestaFija Manejador) CrearCliente(
        HttpStatusCode estado, string cuerpo)
    {
        var manejador = new RespuestaFija(estado, cuerpo);
        var http = new HttpClient(manejador)
        {
            BaseAddress = new Uri("https://programas.example/")
        };
        var correlacion = Substitute.For<ICorrelacionContexto>();
        correlacion.CorrelationId.Returns("correlacion-pausa");
        return (new PoliticaPausaProgramaClient(http, correlacion), manejador);
    }

    private sealed class RespuestaFija(HttpStatusCode estado, string cuerpo) : HttpMessageHandler
    {
        public string? Ruta { get; private set; }
        public string? Correlacion { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Ruta = request.RequestUri?.PathAndQuery;
            Correlacion = request.Headers.TryGetValues("X-Correlation-ID", out var valores)
                ? valores.Single() : null;
            return Task.FromResult(new HttpResponseMessage(estado)
            {
                Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
            });
        }
    }
}
