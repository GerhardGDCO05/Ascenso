using System.Net;
using System.Net.Http.Json;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Calendario;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using Ascenso.Plataforma.Infrastructure.Adapters.Referencias;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

public sealed class VerificadorUsoPeriodoAcademicoTests : IDisposable
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly Transporte _transporte = new();
    private readonly HttpClient _auth;
    private readonly ProveedorServiceTokenPlataforma _tokens;
    private readonly OpcionesProgramasExternos _programas = new()
    {
        Habilitado = true,
        UsaServiceToken = true,
        UrlBase = "https://prg.test/"
    };
    private readonly VerificadorUsoPeriodoAcademicoHttp _verificador;

    public VerificadorUsoPeriodoAcademicoTests()
    {
        _auth = new HttpClient(_transporte, disposeHandler: false);
        _tokens = new ProveedorServiceTokenPlataforma(_auth, new OpcionesServiceTokenPlataforma
        {
            ClientId = "ms-plt-internal",
            ClientSecret = "prueba",
            TokenEndpoint = "https://auth.test/token"
        });
        var periodos = Substitute.For<IPeriodoAcademicoRepository>();
        periodos.ObtenerPorIdSoloLecturaAsync(_id, Arg.Any<CancellationToken>())
            .Returns(PeriodoAcademico.Crear(_id, "2027-1", "Prueba", 1, new DateOnly(2027, 1, 1),
                new DateOnly(2027, 12, 31), DateTimeOffset.UtcNow, Guid.NewGuid()));
        var clientes = Substitute.For<IHttpClientFactory>();
        clientes.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_transporte, disposeHandler: false));
        var referencias = new OpcionesReferenciasExternas
        {
            Becas = new() { Habilitado = true, UsaServiceToken = true, UrlBase = "https://bec.test" }
        };
        _verificador = new VerificadorUsoPeriodoAcademicoHttp(clientes, _tokens, periodos, _programas, referencias);
    }

    public void Dispose()
    {
        _tokens.Dispose();
        _auth.Dispose();
        _transporte.Dispose();
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task ConsultaConToken_SoloPermiteEliminarSinReferencias(bool enPrograma, bool enBeca, bool esperado)
    {
        _transporte.Responder = uri => Respuesta(uri.Host == "prg.test" ? enPrograma : enBeca);

        var resultado = await _verificador.TieneRegistrosAsociadosAsync(_id);

        resultado.Should().Be(esperado);
        _transporte.Consultas.Should().HaveCount(enPrograma ? 1 : 2);
        _transporte.Consultas[0].Should().Be($"https://prg.test/internal/v1/programas/periodos/{_id:D}/uso?codigo=2027-1");
        if (!enPrograma)
        {
            _transporte.Consultas[1].Should().Be($"https://bec.test/internal/v1/becas/periodos/{_id:D}/uso");
        }
    }

    [Theory]
    [InlineData(401, "")]
    [InlineData(403, "")]
    [InlineData(404, "")]
    [InlineData(503, "")]
    [InlineData(204, "")]
    [InlineData(200, "{")]
    [InlineData(200, "{\"periodoAcademicoId\":\"ID\"}")]
    [InlineData(200, "{\"periodoAcademicoId\":\"11111111-1111-1111-1111-111111111111\",\"enUso\":false}")]
    public async Task RespuestaInvalidaDeBecas_ImpideEliminar(int estado, string json)
    {
        _transporte.Responder = uri => uri.Host == "prg.test" ? Respuesta(false) :
            new HttpResponseMessage((HttpStatusCode)estado)
            {
                Content = new StringContent(json.Replace("ID", _id.ToString("D"), StringComparison.Ordinal))
            };

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => _verificador.TieneRegistrosAsociadosAsync(_id));
    }

    [Fact]
    public async Task SinAutenticacionDeServicio_ImpideEliminarSinLlamar()
    {
        _programas.UsaServiceToken = false;
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => _verificador.TieneRegistrosAsociadosAsync(_id));
        _transporte.Consultas.Should().BeEmpty();
    }

    [Fact]
    public async Task TiempoDeEsperaEnProgramas_ImpideEliminar()
    {
        _transporte.Responder = _ => throw new TaskCanceledException();
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => _verificador.TieneRegistrosAsociadosAsync(_id));
    }

    private HttpResponseMessage Respuesta(bool enUso) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(new { periodoAcademicoId = _id, enUso }) };

    private sealed class Transporte : HttpMessageHandler
    {
        public List<string> Consultas { get; } = [];
        public Func<Uri, HttpResponseMessage> Responder { get; set; } = _ => throw new InvalidOperationException();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == "auth.test")
            {
                request.Method.Should().Be(HttpMethod.Post);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "prueba", expires_in = 300 })
                });
            }

            request.Method.Should().Be(HttpMethod.Get);
            request.Headers.Authorization!.ToString().Should().Be("Bearer prueba");
            Consultas.Add(request.RequestUri.AbsoluteUri);
            return Task.FromResult(Responder(request.RequestUri));
        }
    }
}
