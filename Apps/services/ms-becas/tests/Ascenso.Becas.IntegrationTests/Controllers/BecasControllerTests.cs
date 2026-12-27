using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Consultas.ListarBecas;
using Ascenso.Becas.Application.Otorgamiento.Consultas.ObtenerBeca;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Ports;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Controllers;

public sealed class BecasControllerTests : IClassFixture<OfertasBecaApiFactory>
{
    private const string EncabezadoRoles = "X-Test-Roles";
    private const string EncabezadoPostulante = "X-Test-Postulante";
    private const string EncabezadoProgramas = "X-Test-Programas";
    private const string EncabezadoAcr = "X-Test-Acr";

    private readonly OfertasBecaApiFactory _fabricaBase;

    public BecasControllerTests(OfertasBecaApiFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task Debe_ExponerLaRutaDeBeca_ConLosCodigosDeRespuesta_EnOpenApi()
    {
        using var cliente = _fabricaBase.CreateClient();

        var respuesta = await cliente.GetAsync("/openapi/v1.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(
            await respuesta.Content.ReadAsStringAsync());
        var rutas = documento.RootElement.GetProperty("paths");

        rutas.TryGetProperty(
                "/api/v1/becas",
                out var operacionesLista)
            .Should().BeTrue("OpenAPI debe exponer la ruta de listado de becas.");

        operacionesLista.TryGetProperty("get", out var operacionLista).Should().BeTrue(
            "OpenAPI debe exponer el método GET de listado de becas.");

        operacionLista.TryGetProperty("responses", out var respuestasLista).Should().BeTrue();
        foreach (var codigo in new[] { "200", "400", "401", "403" })
        {
            respuestasLista.TryGetProperty(codigo, out _).Should().BeTrue(
                $"OpenAPI debe declarar el código {codigo} para el listado de becas.");
        }

        rutas.TryGetProperty(
                "/api/v1/becas/{becaId}",
                out var operaciones)
            .Should().BeTrue("OpenAPI debe exponer la ruta de consulta de beca.");

        operaciones.TryGetProperty("get", out var operacion).Should().BeTrue(
            "OpenAPI debe exponer el método GET de consulta de beca.");

        operacion.TryGetProperty("responses", out var respuestas).Should().BeTrue();

        foreach (var codigo in new[] { "200", "400", "401", "403", "404" })
        {
            respuestas.TryGetProperty(codigo, out _).Should().BeTrue(
                $"OpenAPI debe declarar el código {codigo} para la consulta de beca.");
        }
    }

    [Fact]
    public async Task Debe_ConsultarBeca_Cuando_ElPostulanteEsDueno()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var beca = CrearBeca(becaId, programaId, postulanteId);
        var almacenamiento = CrearAlmacenamiento(
            ("https://storage.example/becas/carta.pdf", "https://firmada.example/carta.pdf"),
            ("https://storage.example/becas/plantilla-compromiso.pdf", "https://firmada.example/plantilla.pdf"),
            ("https://storage.example/becas/compromiso-firmado.pdf", "https://firmada.example/compromiso.pdf"));

        var consultas = Substitute.For<IQueryDispatcher>();
        consultas
            .ConsultarAsync<ObtenerBecaQuery, BecaDto>(
                Arg.Any<ObtenerBecaQuery>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(beca));

        var consultasBeca = CrearConsultasBeca(
            becaId,
            programaId,
            postulanteId);

        using var fabrica = CrearFabrica(
            consultas: consultas,
            consultasBeca: consultasBeca,
            almacenamiento: almacenamiento);
        using var cliente = fabrica.CreateClient();
        AutenticarComoPostulante(cliente, postulanteId);

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{becaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<BecaDto>();
        cuerpo.Should().BeEquivalentTo(beca with
        {
            Compromiso = beca.Compromiso! with
            {
                UrlPlantillaGenerada = "https://firmada.example/plantilla.pdf",
                UrlPdfFirmado = "https://firmada.example/compromiso.pdf"
            },
            Oferta = beca.Oferta! with
            {
                UrlCartaPdf = "https://firmada.example/carta.pdf"
            }
        });
        cuerpo!.Compromiso.Should().NotBeNull();
        cuerpo.Compromiso!.UrlPlantillaGenerada.Should().Be("https://firmada.example/plantilla.pdf");
        cuerpo.Compromiso.UrlPdfFirmado.Should().Be("https://firmada.example/compromiso.pdf");

        await consultas.Received(1).ConsultarAsync<ObtenerBecaQuery, BecaDto>(
            Arg.Is<ObtenerBecaQuery>(consulta => consulta.BecaId == becaId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ConsultarBeca_Cuando_ElCoordinadorTieneAlcance()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var beca = CrearBeca(becaId, programaId, postulanteId);

        var consultas = Substitute.For<IQueryDispatcher>();
        consultas
            .ConsultarAsync<ObtenerBecaQuery, BecaDto>(
                Arg.Any<ObtenerBecaQuery>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(beca));

        var consultasBeca = CrearConsultasBeca(
            becaId,
            programaId,
            postulanteId);

        using var fabrica = CrearFabrica(
            consultas: consultas,
            consultasBeca: consultasBeca);
        using var cliente = fabrica.CreateClient();
        AutenticarComoCoordinador(cliente, programaId);

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{becaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElPostulanteConsultaUnaBecaAjena()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var consultas = Substitute.For<IQueryDispatcher>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivos>();

        var consultasBeca = CrearConsultasBeca(
            becaId,
            programaId,
            Guid.NewGuid());

        using var fabrica = CrearFabrica(
            consultas: consultas,
            consultasBeca: consultasBeca,
            almacenamiento: almacenamiento);
        using var cliente = fabrica.CreateClient();
        AutenticarComoPostulante(cliente, Guid.NewGuid());

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{becaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await consultas.DidNotReceive().ConsultarAsync<ObtenerBecaQuery, BecaDto>(
            Arg.Any<ObtenerBecaQuery>(),
            Arg.Any<CancellationToken>());
        await almacenamiento.DidNotReceive().ResolverUrlLecturaAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElCoordinadorNoTieneAlcance()
    {
        var becaId = Guid.NewGuid();
        var programaDeLaBeca = Guid.NewGuid();
        var programaDelToken = Guid.NewGuid();
        var consultas = Substitute.For<IQueryDispatcher>();

        var consultasBeca = CrearConsultasBeca(
            becaId,
            programaDeLaBeca,
            Guid.NewGuid());

        using var fabrica = CrearFabrica(
            consultas: consultas,
            consultasBeca: consultasBeca);
        using var cliente = fabrica.CreateClient();
        AutenticarComoCoordinador(cliente, programaDelToken);

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{becaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await consultas.DidNotReceive().ConsultarAsync<ObtenerBecaQuery, BecaDto>(
            Arg.Any<ObtenerBecaQuery>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_LaBecaNoExiste()
    {
        var becaId = Guid.NewGuid();
        var consultas = Substitute.For<IQueryDispatcher>();

        using var fabrica = CrearFabrica(consultas: consultas);
        using var cliente = fabrica.CreateClient();
        AutenticarComoPostulante(cliente, Guid.NewGuid());

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{becaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await consultas.DidNotReceive().ConsultarAsync<ObtenerBecaQuery, BecaDto>(
            Arg.Any<ObtenerBecaQuery>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder401_Cuando_NoHayAutenticacion()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync($"/api/v1/becas/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Debe_ListarBecas_ConAlcanceGlobal_Cuando_EsDireccion()
    {
        var beca = CrearBecaResumen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var esperado = new PaginadoDto<BecaResumenDto>([beca], 1, 10, 1);

        var consultas = Substitute.For<IQueryDispatcher>();
        consultas
            .ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
                Arg.Any<ListarBecasQuery>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(esperado));

        using var fabrica = CrearFabrica(consultas: consultas);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(EncabezadoRoles, "DIRECCION");

        var respuesta = await cliente.GetAsync("/api/v1/becas?pagina=1&tamanoPagina=10");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<PaginadoDto<BecaResumenDto>>();
        cuerpo.Should().BeEquivalentTo(esperado);
        await consultas.Received(1).ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
            Arg.Is<ListarBecasQuery>(q =>
                q.PostulanteEstudianteId == null
                && q.ProgramasPermitidos == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ListarBecas_RestringiendoAProgramas_Cuando_EsCoordinador()
    {
        var programaId = Guid.NewGuid();
        var consultas = Substitute.For<IQueryDispatcher>();
        consultas
            .ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
                Arg.Any<ListarBecasQuery>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PaginadoDto<BecaResumenDto>([], 1, 10, 0)));

        using var fabrica = CrearFabrica(consultas: consultas);
        using var cliente = fabrica.CreateClient();
        AutenticarComoCoordinador(cliente, programaId);

        var respuesta = await cliente.GetAsync($"/api/v1/becas?programaBecaId={programaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        await consultas.Received(1).ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
            Arg.Is<ListarBecasQuery>(q =>
                q.ProgramasPermitidos != null
                && q.ProgramasPermitidos.Contains(programaId)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder403_AlListarBecas_Cuando_CoordinadorNoTieneAlcanceOEsProgramaAjeno()
    {
        var programaPropio = Guid.NewGuid();
        var programaAjeno = Guid.NewGuid();
        using var fabrica = CrearFabrica();

        using var clienteSinProgramas = fabrica.CreateClient();
        clienteSinProgramas.DefaultRequestHeaders.Add(EncabezadoRoles, "COORDINADOR_PROGRAMA");
        var respSinProgramas = await clienteSinProgramas.GetAsync("/api/v1/becas");
        respSinProgramas.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var clienteAjeno = fabrica.CreateClient();
        AutenticarComoCoordinador(clienteAjeno, programaPropio);
        var respAjeno = await clienteAjeno.GetAsync($"/api/v1/becas?programaBecaId={programaAjeno}");
        respAjeno.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Debe_ListarBecas_RestringiendoATitular_YFallarCerradoSinClaim_Cuando_EsBecario()
    {
        var postulanteId = Guid.NewGuid();
        var consultas = Substitute.For<IQueryDispatcher>();
        consultas
            .ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
                Arg.Any<ListarBecasQuery>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PaginadoDto<BecaResumenDto>([], 1, 10, 0)));

        using var fabrica = CrearFabrica(consultas: consultas);

        using var clienteOk = fabrica.CreateClient();
        clienteOk.DefaultRequestHeaders.Add(EncabezadoRoles, "BECARIO");
        clienteOk.DefaultRequestHeaders.Add(EncabezadoPostulante, postulanteId.ToString());
        var respOk = await clienteOk.GetAsync("/api/v1/becas");
        respOk.StatusCode.Should().Be(HttpStatusCode.OK);
        await consultas.Received(1).ConsultarAsync<ListarBecasQuery, PaginadoDto<BecaResumenDto>>(
            Arg.Is<ListarBecasQuery>(q => q.PostulanteEstudianteId == postulanteId),
            Arg.Any<CancellationToken>());

        using var clienteSinClaim = fabrica.CreateClient();
        clienteSinClaim.DefaultRequestHeaders.Add(EncabezadoRoles, "BECARIO");
        var respSinClaim = await clienteSinClaim.GetAsync("/api/v1/becas");
        respSinClaim.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Debe_Responder401Y403Y400_AlListarBecas_SegunAutenticacionRolYValidacion()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IConsultasBeca>();
                servicios.AddSingleton(Substitute.For<IConsultasBeca>());
            });
        });

        using var clienteAnonimo = fabrica.CreateClient();
        (await clienteAnonimo.GetAsync("/api/v1/becas")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var clienteNoAutorizado = fabrica.CreateClient();
        clienteNoAutorizado.DefaultRequestHeaders.Add(EncabezadoRoles, "ENLACE_UNIVERSIDAD");
        (await clienteNoAutorizado.GetAsync("/api/v1/becas")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var clienteDireccion = fabrica.CreateClient();
        clienteDireccion.DefaultRequestHeaders.Add(EncabezadoRoles, "DIRECCION");
        (await clienteDireccion.GetAsync("/api/v1/becas?pagina=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await clienteDireccion.GetAsync("/api/v1/becas?estadoCompromiso=INVALIDO")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static BecaResumenDto CrearBecaResumen(
        Guid becaId,
        Guid programaId,
        Guid postulanteId)
        => new(
            becaId,
            "BEC-2026-0001",
            postulanteId,
            "V-25251772",
            Guid.NewGuid(),
            programaId,
            "Beca Excelencia",
            Guid.NewGuid(),
            1,
            8,
            "ACTIVA",
            "TOTAL",
            100m,
            1500m,
            0m,
            true,
            false,
            null,
            null,
            false,
            new DateOnly(2026, 12, 10),
            new DateOnly(2026, 12, 12),
            null);

    private WebApplicationFactory<Program> CrearFabrica(
        IQueryDispatcher? consultas = null,
        IConsultasBeca? consultasBeca = null,
        IAlmacenamientoArchivos? almacenamiento = null)
        => _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IQueryDispatcher>();
                servicios.AddSingleton(
                    consultas ?? Substitute.For<IQueryDispatcher>());

                servicios.RemoveAll<IConsultasBeca>();
                servicios.AddSingleton(
                    consultasBeca ?? Substitute.For<IConsultasBeca>());

                servicios.RemoveAll<IAlmacenamientoArchivos>();
                servicios.AddSingleton(
                    almacenamiento ?? CrearAlmacenamiento());
            });
        });

    private static IAlmacenamientoArchivos CrearAlmacenamiento(
        params (string Referencia, string UrlLectura)[] urls)
    {
        var almacenamiento = Substitute.For<IAlmacenamientoArchivos>();
        var urlsPorReferencia = urls.ToDictionary(
            par => par.Referencia,
            par => par.UrlLectura,
            StringComparer.Ordinal);
        almacenamiento
            .ResolverUrlLecturaAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var referenciaSolicitada = call.Arg<string>();
                return Task.FromResult(urlsPorReferencia.TryGetValue(
                    referenciaSolicitada,
                    out var urlLectura)
                        ? urlLectura
                        : referenciaSolicitada);
            });

        return almacenamiento;
    }

    private static IConsultasBeca CrearConsultasBeca(
        Guid becaId,
        Guid programaId,
        Guid postulanteId)
    {
        var consultas = Substitute.For<IConsultasBeca>();
        consultas
            .ObtenerRecursoBecaAsync(
                becaId,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<RecursoBecaDto?>(
                new RecursoBecaDto(
                    becaId,
                    programaId,
                    postulanteId)));

        return consultas;
    }

    private static BecaDto CrearBeca(
        Guid becaId,
        Guid programaId,
        Guid postulanteId)
        => new(
            becaId,
            "BEC-2026-0001",
            postulanteId,
            Guid.NewGuid(),
            programaId,
            "Beca de excelencia",
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            10,
            "OTORGADA",
            null,
            new PoliticaCoberturaDto(
                "PARCIAL",
                50m,
                0m,
                "USD"),
            750m,
            0m,
            true,
            true,
            false,
            false,
            new DateOnly(2026, 11, 15),
            null,
            null,
            new OfertaBecaDto(
                Guid.NewGuid(),
                becaId,
                Guid.NewGuid(),
                programaId,
                "Beca de excelencia",
                Guid.NewGuid(),
                "PENDIENTE_RESPUESTA",
                750m,
                7500m,
                10,
                new CondicionesPermanenciaDto(14m, 4, 1, 20, "REVOCACION"),
                "https://storage.example/becas/carta.pdf",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddDays(15),
                null,
                null),
            new CompromisoBecarioDto(
                Guid.NewGuid(),
                becaId,
                "PENDIENTE_CARGA",
                0,
                "https://storage.example/becas/plantilla-compromiso.pdf",
                "https://storage.example/becas/compromiso-firmado.pdf",
                null,
                null,
                null,
                null),
            []);

    private static void AutenticarComoPostulante(
        HttpClient cliente,
        Guid postulanteId)
    {
        cliente.DefaultRequestHeaders.Add(
            EncabezadoRoles,
            "POSTULANTE");
        cliente.DefaultRequestHeaders.Add(
            EncabezadoPostulante,
            postulanteId.ToString());
    }

    private static void AutenticarComoCoordinador(
        HttpClient cliente,
        Guid programaId)
    {
        cliente.DefaultRequestHeaders.Add(
            EncabezadoRoles,
            "COORDINADOR_PROGRAMA");
        cliente.DefaultRequestHeaders.Add(
            EncabezadoProgramas,
            programaId.ToString());
        cliente.DefaultRequestHeaders.Add(
            EncabezadoAcr,
            "urn:ascenso:loa:2fa");
    }
}
