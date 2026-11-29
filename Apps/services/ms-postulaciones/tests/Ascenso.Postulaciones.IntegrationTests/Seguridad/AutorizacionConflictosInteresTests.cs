using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.IntegrationTests.Controllers;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Seguridad;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AutorizacionConflictosInteresTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _fabricaBase;
    private readonly PostgreSqlFixture _fixture;

    public AutorizacionConflictosInteresTests(
        WebApplicationFactory<Program> fabricaBase,
        PostgreSqlFixture fixture)
    {
        _fabricaBase = fabricaBase;
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_RegistrarLasCuatroPoliticasConSusRolesExactos_Cuando_SeConfiguraLaApi()
    {
        PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres.Should().Be("RegistroConflictoInteres");
        PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion.Should().Be("ConsultaConflictosInteresPostulacion");
        PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres.Should().Be("ListadoAlertasConflictosInteres");
        PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres.Should().Be("GestionDelegacionConflictoInteres");

        using var fabrica = FabricaApiConflictosInteres.Crear(_fabricaBase, _fixture);
        using var scope = fabrica.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var politicaRegistro = (await proveedorPoliticas.GetPolicyAsync(
            PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres))!;
        var politicaConsulta = (await proveedorPoliticas.GetPolicyAsync(
            PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion))!;
        var politicaAlertas = (await proveedorPoliticas.GetPolicyAsync(
            PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres))!;
        var politicaDelegacion = (await proveedorPoliticas.GetPolicyAsync(
            PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres))!;

        var miembro = CrearPrincipal("MIEMBRO_COMITE");
        var coordinador = CrearPrincipal("COORDINADOR_PROGRAMA");
        var direccion = CrearPrincipal("DIRECCION");
        var postulante = CrearPrincipal("POSTULANTE");

        (await servicioAutorizacion.AuthorizeAsync(miembro, null, politicaRegistro)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(coordinador, null, politicaRegistro)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(direccion, null, politicaRegistro)).Succeeded.Should().BeFalse();
        (await servicioAutorizacion.AuthorizeAsync(postulante, null, politicaRegistro)).Succeeded.Should().BeFalse();

        (await servicioAutorizacion.AuthorizeAsync(miembro, null, politicaConsulta)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(coordinador, null, politicaConsulta)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(direccion, null, politicaConsulta)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(postulante, null, politicaConsulta)).Succeeded.Should().BeFalse();

        (await servicioAutorizacion.AuthorizeAsync(miembro, null, politicaAlertas)).Succeeded.Should().BeFalse();
        (await servicioAutorizacion.AuthorizeAsync(coordinador, null, politicaAlertas)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(direccion, null, politicaAlertas)).Succeeded.Should().BeTrue();

        (await servicioAutorizacion.AuthorizeAsync(miembro, null, politicaDelegacion)).Succeeded.Should().BeFalse();
        (await servicioAutorizacion.AuthorizeAsync(coordinador, null, politicaDelegacion)).Succeeded.Should().BeTrue();
        (await servicioAutorizacion.AuthorizeAsync(direccion, null, politicaDelegacion)).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_ManejadorAutorizacionEvaluaPoliticaDeConflictos(
        string politica)
    {
        var manejador = new ManejadorResultadoAutorizacionRubricas();
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = "/api/v1/conflictos-interes";
        contexto.Response.Body = new MemoryStream();
        contexto.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new AuthorizeAttribute(politica)),
            "EndpointConflictosPrueba"));

        var politicaAutorizacion = new AuthorizationPolicyBuilder()
            .RequireRole(PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma)
            .Build();

        await manejador.HandleAsync(
            _ => Task.CompletedTask,
            contexto,
            politicaAutorizacion,
            PolicyAuthorizationResult.Forbid());

        contexto.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        contexto.Response.Body.Seek(0, SeekOrigin.Begin);
        using var doc = await JsonDocument.ParseAsync(contexto.Response.Body);
        doc.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    [Fact]
    public async Task Debe_Retornar401EnLosCuatroEndpoints_Cuando_NoHayToken()
    {
        var postulacionId = Guid.CreateVersion7();
        var conflictoId = Guid.CreateVersion7();

        using var fabrica = FabricaApiConflictosInteres.Crear(_fabricaBase, _fixture);
        using var cliente = fabrica.CreateClient();

        var respuestas = new[]
        {
            await cliente.PostAsJsonAsync(
                $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
                new { motivoJustificado = "Relación familiar directa con el postulante." }),
            await cliente.GetAsync($"/api/v1/postulaciones/{postulacionId}/conflictos-interes"),
            await cliente.GetAsync("/api/v1/conflictos-interes"),
            await cliente.PostAsJsonAsync(
                $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion",
                new { usuarioDelegadoId = Guid.CreateVersion7(), tipoDelegado = "DIRECCION" })
        };

        foreach (var respuesta in respuestas)
        {
            respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Debe_DenegarCon403PermisoDenegado_Cuando_ElRolNoEstaAutorizadoParaLaRuta()
    {
        var postulacionId = Guid.CreateVersion7();
        var conflictoId = Guid.CreateVersion7();

        using var fabrica = FabricaApiConflictosInteres.Crear(_fabricaBase, _fixture);

        // DIRECCION no puede registrar conflicto
        using var clienteDireccion = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            Guid.CreateVersion7(),
            ["DIRECCION"]);
        var respDireccionRegistro = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo justificado suficientemente largo." });

        respDireccionRegistro.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarPermisoDenegadoAsync(respDireccionRegistro);

        // MIEMBRO_COMITE no accede a listado paginado ni a delegación
        using var clienteMiembro = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            Guid.CreateVersion7(),
            ["MIEMBRO_COMITE"]);

        var respMiembroAlertas = await clienteMiembro.GetAsync("/api/v1/conflictos-interes");
        respMiembroAlertas.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarPermisoDenegadoAsync(respMiembroAlertas);

        var respMiembroDelegacion = await clienteMiembro.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion",
            new { usuarioDelegadoId = Guid.CreateVersion7(), tipoDelegado = "COORDINADOR" });
        respMiembroDelegacion.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarPermisoDenegadoAsync(respMiembroDelegacion);

        // POSTULANTE no accede a ninguna ruta
        using var clientePostulante = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            Guid.CreateVersion7(),
            ["POSTULANTE"]);
        var respPostulanteConsulta = await clientePostulante.GetAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        respPostulanteConsulta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarPermisoDenegadoAsync(respPostulanteConsulta);
    }

    private static async Task VerificarPermisoDenegadoAsync(HttpResponseMessage respuesta)
    {
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    private static ClaimsPrincipal CrearPrincipal(string rol)
    {
        var identidad = new ClaimsIdentity(
            [
                new Claim("sub", Guid.NewGuid().ToString()),
                new Claim("roles", rol)
            ],
            authenticationType: FabricaApiConflictosInteres.EsquemaPrueba,
            nameType: "sub",
            roleType: "roles");

        return new ClaimsPrincipal(identidad);
    }
}
