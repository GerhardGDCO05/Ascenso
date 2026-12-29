using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Ascenso.Programas.IntegrationTests.Seguridad;

public sealed class ConfiguracionSeguridadTests
{
    [Fact]
    public async Task Debe_ResolverPoliticasExistentesYNuevasPoliticasDePermisos()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddAuthorization(opciones =>
            opciones.AddPolicy("politica-por-rol", politica => politica.RequireRole("operador")));

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:Authority"] = string.Empty,
                ["Keycloak:Audience"] = string.Empty
            })
            .Build();

        servicios.AgregarSeguridadProgramas(configuracion);

        using var proveedorServicios = servicios.BuildServiceProvider();
        var proveedorPoliticas = proveedorServicios.GetRequiredService<IAuthorizationPolicyProvider>();
        var esquemas = await proveedorServicios
            .GetRequiredService<IAuthenticationSchemeProvider>()
            .GetAllSchemesAsync();
        Assert.Contains(
            esquemas,
            esquema => esquema.Name == AutenticacionNoConfiguradaHandler.Esquema);

        var politicaExistente = await proveedorPoliticas.GetPolicyAsync("politica-por-rol");
        Assert.NotNull(politicaExistente);
        Assert.Contains(politicaExistente.Requirements, requisito => requisito is RolesAuthorizationRequirement);

        var politicaConvocatorias = await proveedorPoliticas.GetPolicyAsync(PermisosConvocatoria.Publicar);
        Assert.NotNull(politicaConvocatorias);
        Assert.Contains(politicaConvocatorias.Requirements, requisito => requisito is DenyAnonymousAuthorizationRequirement);
        Assert.Contains(
            politicaConvocatorias.Requirements,
            requisito => requisito is RequisitoPermiso permiso
                && permiso.Permiso == PermisosConvocatoria.Publicar);

        var politicaProgramas = await proveedorPoliticas.GetPolicyAsync(PermisosPrograma.AsignarCupos);
        Assert.NotNull(politicaProgramas);
        Assert.Contains(politicaProgramas.Requirements, requisito => requisito is DenyAnonymousAuthorizationRequirement);
        Assert.Contains(
            politicaProgramas.Requirements,
            requisito => requisito is RequisitoPermiso permiso
                && permiso.Permiso == PermisosPrograma.AsignarCupos);

        var politicaUniversidades = await proveedorPoliticas.GetPolicyAsync(PermisosUniversidad.Leer);
        Assert.NotNull(politicaUniversidades);
        Assert.Contains(politicaUniversidades.Requirements, requisito => requisito is DenyAnonymousAuthorizationRequirement);
        Assert.Contains(
            politicaUniversidades.Requirements,
            requisito => requisito is RequisitoPermiso permiso
                && permiso.Permiso == PermisosUniversidad.Leer);
    }

    [Fact]
    public void Debe_ConfigurarJwtBearerConLosClaimsDeKeycloak()
    {
        const string authority = "https://identidad.example.org/realms/ascenso";
        const string audience = "ascenso-api";
        var servicios = new ServiceCollection();
        servicios.AddLogging();

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:Authority"] = authority,
                ["Keycloak:Audience"] = audience,
                ["Keycloak:RequireHttpsMetadata"] = "true",
                ["Keycloak:RoleClaimType"] = "roles"
            })
            .Build();

        servicios.AgregarSeguridadProgramas(configuracion);

        using var proveedorServicios = servicios.BuildServiceProvider();
        var opciones = proveedorServicios
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal(authority, opciones.Authority);
        Assert.Equal(audience, opciones.Audience);
        Assert.True(opciones.RequireHttpsMetadata);
        Assert.False(opciones.MapInboundClaims);
        Assert.True(opciones.TokenValidationParameters.ValidateIssuer);
        Assert.Equal(authority, opciones.TokenValidationParameters.ValidIssuer);
        Assert.Equal("roles", opciones.TokenValidationParameters.RoleClaimType);
    }

    [Fact]
    public async Task Debe_RechazarCon401_Cuando_TokenJwtNoIncluyeAudienciaAscensoApi()
    {
        const string issuer = "https://identidad.example.org/realms/ascenso";
        const string claveSecreta = "clave-simetrica-de-prueba-para-jwt-audiencia-ascenso-2026-min-32-bytes";
        var llave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(claveSecreta));
        var credenciales = new SigningCredentials(llave, SecurityAlgorithms.HmacSha256);

        using var factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Programas", string.Empty);
            builder.UseSetting("Keycloak:Authority", issuer);
            builder.UseSetting("Keycloak:Audience", "ascenso-api");
            builder.UseSetting("Keycloak:RequireHttpsMetadata", "false");

            builder.ConfigureAppConfiguration((_, configuracion) =>
                configuracion.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Programas"] = string.Empty,
                    ["Keycloak:Authority"] = issuer,
                    ["Keycloak:Audience"] = "ascenso-api",
                    ["Keycloak:RequireHttpsMetadata"] = "false",
                    ["Mensajeria:Transporte"] = "InMemory"
                }));

            builder.ConfigureTestServices(servicios =>
            {
                servicios.AddScoped(_ => Substitute.For<IProgramaInternoReader>());
                servicios.AddScoped(_ => Substitute.For<IProgramaBecaRepository>());
                servicios.AddScoped(_ => Substitute.For<IDonanteRepository>());
                servicios.AddScoped(_ => Substitute.For<IUniversidadAliadaRepository>());
                servicios.AddSingleton(Substitute.For<ICifradorCuentaInstitucional>());
                servicios.AddScoped(_ => Substitute.For<IIdempotenciaOperacionStore>());
                servicios.AddScoped(_ => Substitute.For<IUnitOfWork>());
                servicios.AddScoped(_ => Substitute.For<IIntegrationEventPublisher>());

                servicios.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
                {
                    var oidcConfig = new OpenIdConnectConfiguration { Issuer = issuer };
                    oidcConfig.SigningKeys.Add(llave);
                    opciones.Authority = null;
                    opciones.Configuration = oidcConfig;
                    opciones.TokenValidationParameters.ValidIssuer = issuer;
                    opciones.TokenValidationParameters.IssuerSigningKey = llave;
                    opciones.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    opciones.TokenValidationParameters.ValidateAudience = true;
                    opciones.TokenValidationParameters.ValidAudience = "ascenso-api";
                });
            });
        });

        using var cliente = factory.CreateClient();
        var ruta = $"/internal/v1/programas/{Guid.NewGuid():D}/disponibilidad";

        // 1. Token con audiencia incorrecta -> 401 Unauthorized
        var tokenAudienciaInvalida = CrearJwt(issuer, "otra-audiencia", credenciales);
        using (var reqInvalida = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqInvalida.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenAudienciaInvalida);
            var respInvalida = await cliente.SendAsync(reqInvalida);
            Assert.Equal(HttpStatusCode.Unauthorized, respInvalida.StatusCode);
        }

        // 2. Token sin audiencia -> 401 Unauthorized
        var tokenSinAudiencia = CrearJwt(issuer, null, credenciales);
        using (var reqSinAud = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqSinAud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenSinAudiencia);
            var respSinAud = await cliente.SendAsync(reqSinAud);
            Assert.Equal(HttpStatusCode.Unauthorized, respSinAud.StatusCode);
        }

        // 3. Token con audiencia ascenso-api y permiso programas:leer -> autenticado (404 porque el programa mock no existe)
        var tokenValido = CrearJwt(issuer, "ascenso-api", credenciales);
        using (var reqValida = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqValida.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenValido);
            var respValida = await cliente.SendAsync(reqValida);
            var wwwAuth = string.Join(" | ", respValida.Headers.WwwAuthenticate);
            Assert.True(
                respValida.StatusCode == HttpStatusCode.NotFound,
                $"Esperado 404 NotFound, recibido {(int)respValida.StatusCode} ({respValida.StatusCode}). WWW-Authenticate: {wwwAuth}");
        }
    }

    private static string CrearJwt(string issuer, string? audience, SigningCredentials credenciales)
    {
        var claims = new List<Claim>
        {
            new("sub", Guid.NewGuid().ToString("D")),
            new("preferred_username", "service-account-ms-bec-internal"),
            new("permissions", "programas:leer")
        };

        var descriptor = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credenciales);

        return new JwtSecurityTokenHandler().WriteToken(descriptor);
    }
}
