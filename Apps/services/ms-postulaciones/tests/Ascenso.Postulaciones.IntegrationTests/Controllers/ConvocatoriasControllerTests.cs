using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class ConvocatoriasControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string EsquemaPrueba = "TestJwt";
    private const string HeaderSub = "X-Test-Sub";

    private readonly WebApplicationFactory<Program> _fabricaBase;

    public ConvocatoriasControllerTests(WebApplicationFactory<Program> fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task Debe_Retornar200ConLista_Cuando_ExistenConvocatoriasAbiertas()
    {
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns([CrearAbierta("CONV-01")]);

        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync("/api/v1/convocatorias/abiertas");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<IReadOnlyList<ConvocatoriaAbiertaDto>>();
        dto.Should().ContainSingle(x => x.Codigo == "CONV-01");
    }

    [Fact]
    public async Task Debe_Retornar200ConArregloVacio_Cuando_NoHayConvocatoriasAbiertas()
    {
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ConvocatoriaAbiertaInformacion>());

        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync("/api/v1/convocatorias/abiertas");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<IReadOnlyList<ConvocatoriaAbiertaDto>>();
        dto.Should().BeEmpty();
    }

    [Fact]
    public async Task Debe_Retornar503_Cuando_FallaDependenciaAlConsultarAbiertas()
    {
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync("/api/v1/convocatorias/abiertas");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await VerificarCodigoErrorAsync(respuesta, "DEPENDENCIA_NO_DISPONIBLE");
    }

    [Fact]
    public async Task Debe_Retornar401_Cuando_NoHayTokenEnAbiertasNiDetalle()
    {
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();

        var abiertas = await cliente.GetAsync("/api/v1/convocatorias/abiertas");
        var detalle = await cliente.GetAsync($"/api/v1/convocatorias/{Guid.NewGuid():D}");

        abiertas.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        detalle.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await clienteConvocatorias.DidNotReceiveWithAnyArgs().ConsultarAbiertasAsync(default);
    }

    [Fact]
    public async Task Debe_Retornar200AbiertaTrue_Cuando_ConvocatoriaPublicadaEstaEnVentana()
    {
        var ahora = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var convocatoria = CrearDetalle(
            EstadoConvocatoria.Publicada,
            ahora.AddDays(-5),
            ahora.AddDays(5));

        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        using var fabrica = CrearFabrica(clienteConvocatorias, new RelojFijo(ahora));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync($"/api/v1/convocatorias/{convocatoria.Id:D}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<ConvocatoriaPublicaDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(convocatoria.Id);
        dto.Estado.Should().Be("PUBLICADA");
        dto.AbiertaParaPostulacion.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_Retornar200AbiertaFalse_Cuando_ConvocatoriaEstaCerrada()
    {
        var ahora = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var convocatoria = CrearDetalle(
            EstadoConvocatoria.Cerrada,
            ahora.AddDays(-10),
            ahora.AddDays(-1));

        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        using var fabrica = CrearFabrica(clienteConvocatorias, new RelojFijo(ahora));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync($"/api/v1/convocatorias/{convocatoria.Id:D}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<ConvocatoriaPublicaDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("CERRADA");
        dto.AbiertaParaPostulacion.Should().BeFalse();
    }

    [Theory]
    [InlineData(EstadoConvocatoria.Borrador)]
    [InlineData(EstadoConvocatoria.Cancelada)]
    public async Task Debe_Retornar404_Cuando_ConvocatoriaEsBorradorOCancelada(EstadoConvocatoria estado)
    {
        var ahora = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var convocatoria = CrearDetalle(estado, ahora.AddDays(-1), ahora.AddDays(5));

        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        using var fabrica = CrearFabrica(clienteConvocatorias, new RelojFijo(ahora));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync($"/api/v1/convocatorias/{convocatoria.Id:D}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_NO_ENCONTRADA");
    }

    [Fact]
    public async Task Debe_Retornar404_Cuando_ConvocatoriaNoExisteEnMsPrg()
    {
        var id = Guid.NewGuid();
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ObtenerPorIdAsync(id, Arg.Any<CancellationToken>())
            .Returns((ConvocatoriaInformacion?)null);

        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync($"/api/v1/convocatorias/{id:D}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_NO_ENCONTRADA");
    }

    [Fact]
    public async Task Debe_Retornar400_Cuando_ConvocatoriaIdEsGuidVacio()
    {
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync("/api/v1/convocatorias/00000000-0000-0000-0000-000000000000");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_ID_REQUERIDO");
    }

    [Fact]
    public async Task Debe_Retornar503_Cuando_FallaDependenciaAlConsultarDetalle()
    {
        var id = Guid.NewGuid();
        var clienteConvocatorias = Substitute.For<IConvocatoriasClient>();
        clienteConvocatorias.ObtenerPorIdAsync(id, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        using var fabrica = CrearFabrica(clienteConvocatorias);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync($"/api/v1/convocatorias/{id:D}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await VerificarCodigoErrorAsync(respuesta, "DEPENDENCIA_NO_DISPONIBLE");
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IConvocatoriasClient clienteConvocatorias,
        TimeProvider? timeProvider = null)
    {
        return _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IPostulanteRepository>();
                servicios.RemoveAll<IRubricaRepository>();
                servicios.RemoveAll<IComiteEvaluadorRepository>();
                servicios.RemoveAll<IAsignacionEvaluacionRepository>();
                servicios.RemoveAll<IExcepcionEvaluadorUnicoRepository>();
                servicios.RemoveAll<IPeriodoAcademicoClient>();
                servicios.RemoveAll<ICatalogoAcademicoClient>();
                servicios.RemoveAll<IConvocatoriasClient>();
                servicios.RemoveAll<IUnitOfWork>();
                servicios.RemoveAll<TimeProvider>();

                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(clienteConvocatorias);
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(timeProvider ?? TimeProvider.System);

                servicios.AddAuthentication(opciones =>
                    {
                        opciones.DefaultAuthenticateScheme = EsquemaPrueba;
                        opciones.DefaultChallengeScheme = EsquemaPrueba;
                        opciones.DefaultScheme = EsquemaPrueba;
                    })
                    .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionPrueba>(
                        EsquemaPrueba,
                        _ => { });
            });
        });
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static ConvocatoriaAbiertaInformacion CrearAbierta(string codigo)
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);

        return new ConvocatoriaAbiertaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            codigo,
            $"Nombre {codigo}",
            Guid.NewGuid(),
            apertura,
            cierre,
            cierre.AddDays(1),
            cierre.AddDays(2),
            cierre.AddDays(8),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [Guid.NewGuid()], [Guid.NewGuid()]),
            []);
    }

    private static ConvocatoriaInformacion CrearDetalle(
        EstadoConvocatoria estado,
        DateTimeOffset apertura,
        DateTimeOffset cierre)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026",
            "Convocatoria Nacional",
            Guid.NewGuid(),
            estado,
            apertura,
            cierre,
            cierre.AddDays(1),
            cierre.AddDays(2),
            cierre.AddDays(8),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [Guid.NewGuid()], [Guid.NewGuid()]),
            [],
            estado == EstadoConvocatoria.Borrador ? null : apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    private sealed class ManejadorAutenticacionPrueba : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public ManejadorAutenticacionPrueba(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers.TryGetValue(HeaderSub, out var valoresSub))
            {
                var sub = valoresSub.FirstOrDefault();
                var identidad = new ClaimsIdentity(
                    [new Claim("sub", sub ?? string.Empty)],
                    EsquemaPrueba);
                return Task.FromResult(AuthenticateResult.Success(
                    new AuthenticationTicket(new ClaimsPrincipal(identidad), EsquemaPrueba)));
            }

            return Task.FromResult(AuthenticateResult.NoResult());
        }
    }
}
