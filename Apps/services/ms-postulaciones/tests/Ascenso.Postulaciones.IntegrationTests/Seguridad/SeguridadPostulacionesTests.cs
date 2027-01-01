using System.Security.Claims;
using System.Text;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Postulaciones.IntegrationTests.Seguridad;

// Seguridad MS-POS: configuración JwtBearer (Keycloak:Authority vs Keycloak:Issuer en Docker) y paridad PBAC en políticas internas.
public sealed class SeguridadPostulacionesTests
{
    private const string AuthorityDocker = "http://keycloak:8080/realms/ascenso";
    private const string IssuerPublico = "http://localhost:8080/realms/ascenso";
    private const string AudienciaPostulaciones = "ascenso-api";
    private const string ClavePruebaHs256 = "clave-simetrica-pruebas-jwt-ms-pos-con-mas-de-32-bytes-2026!";
    private static readonly DateTime _fechaEmisionFijaUtc = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    // Docker: Cuando Keycloak:Issuer está configurado, JwtBearer usa Authority para metadatos e Issuer como ValidIssuer.
    [Fact]
    public void ConfiguracionJwtBearer_ConKeycloakIssuerConfiguradoEnDocker_UsaIssuerComoValidIssuerSeparadoDeAuthority()
    {
        // Arrange
        const string authorityConEspacios = $"  {AuthorityDocker}  ";
        const string issuerConEspacios = $"  {IssuerPublico}  ";
        const string audienceConEspacios = $"  {AudienciaPostulaciones}  ";

        // Act
        var opciones = ObtenerOpcionesJwtBearer(authorityConEspacios, issuerConEspacios, audienceConEspacios);

        // Assert
        opciones.Authority.Should().Be(AuthorityDocker);
        opciones.Audience.Should().Be(AudienciaPostulaciones);
        opciones.MapInboundClaims.Should().BeFalse();
        opciones.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
        opciones.TokenValidationParameters.ValidIssuer.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateAudience.Should().BeTrue();
    }

    // Retrocompatibilidad: Si Keycloak:Issuer está vacío, mantiene el emisor válido sobre Keycloak:Authority.
    [Fact]
    public void ConfiguracionJwtBearer_SinKeycloakIssuer_UsaAuthorityComoValidIssuer()
    {
        // Arrange
        const string issuerVacio = "";

        // Act
        var opciones = ObtenerOpcionesJwtBearer(IssuerPublico, issuerVacio, AudienciaPostulaciones);

        // Assert
        opciones.Authority.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
        opciones.TokenValidationParameters.ValidIssuer.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateAudience.Should().BeTrue();
    }

    // Entorno sin Keycloak: Sin Authority ni Issuer, mantiene ValidateIssuer desactivado.
    [Fact]
    public void ConfiguracionJwtBearer_SinAuthorityNiIssuer_MantieneValidacionDeIssuerDesactivada()
    {
        // Arrange
        const string vacio = "";

        // Act
        var opciones = ObtenerOpcionesJwtBearer(vacio, vacio, vacio);

        // Assert
        opciones.Authority.Should().BeNull();
        opciones.TokenValidationParameters.ValidateIssuer.Should().BeFalse();
        opciones.TokenValidationParameters.ValidIssuer.Should().BeNull();
        opciones.TokenValidationParameters.ValidateAudience.Should().BeFalse();
    }

    // Validación JWT Docker: Acepta token emitido con el emisor público cuando Authority apunta al host interno.
    [Fact]
    public async Task ValidarTokenJwt_ConAuthorityInternaYKeycloakIssuerPublico_AceptaTokenDelEmisorPublico()
    {
        // Arrange
        var (manejador, parametros, token) = CrearEscenarioValidacionJwt(IssuerPublico);

        // Act
        var resultado = await manejador.ValidateTokenAsync(token, parametros);

        // Assert
        resultado.IsValid.Should().BeTrue();
        resultado.Exception.Should().BeNull();
    }

    // Validación JWT Docker: Rechaza token con emisor incorrecto (host interno) cuando ValidIssuer es el emisor público.
    [Fact]
    public async Task ValidarTokenJwt_ConAuthorityInternaYKeycloakIssuerPublico_RechazaTokenDelEmisorIncorrecto()
    {
        // Arrange
        var (manejador, parametros, token) = CrearEscenarioValidacionJwt(AuthorityDocker);

        // Act
        var resultado = await manejador.ValidateTokenAsync(token, parametros);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Exception.Should().BeOfType<SecurityTokenInvalidIssuerException>();
    }

    // Paridad PBAC: ConsultaAdjudicabilidadInterna evalúa claim permissions serializado como arreglo JSON.
    [Theory]
    [InlineData("[\"convocatorias:leer\",\"postulaciones:leer\"]", true)]
    [InlineData("[\"convocatorias:leer\",\"POSTULACIONES:LEER_TODAS\"]", true)]
    [InlineData("[\"convocatorias:leer\",\"postulaciones:escribir\"]", false)]
    public async Task PoliticaConsultaAdjudicabilidadInterna_ConClaimPermissionsEnArregloJson_EvaluaCorrectamente(
        string claimPermissionsJson,
        bool esperado)
    {
        // Arrange
        var usuario = CrearPrincipalConClaimPermissions(claimPermissionsJson);
        using var fabrica = PostulacionesWebApplicationFactory.Crear();
        var autorizador = fabrica.Services.GetRequiredService<IAuthorizationService>();

        // Act
        var resultado = await autorizador.AuthorizeAsync(
            usuario,
            resource: null,
            PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna);

        // Assert
        resultado.Succeeded.Should().Be(esperado);
    }

    // Paridad PBAC: RegistroVacanteListaEsperaInterna evalúa claim permissions serializado como arreglo JSON.
    [Theory]
    [InlineData("[\"convocatorias:leer\",\"postulaciones:escribir\"]", true)]
    [InlineData("[\"POSTULACIONES:ESCRIBIR\"]", true)]
    [InlineData("[\"convocatorias:leer\",\"postulaciones:leer_todas\"]", false)]
    public async Task PoliticaRegistroVacanteListaEsperaInterna_ConClaimPermissionsEnArregloJson_EvaluaCorrectamente(
        string claimPermissionsJson,
        bool esperado)
    {
        // Arrange
        var usuario = CrearPrincipalConClaimPermissions(claimPermissionsJson);
        using var fabrica = PostulacionesWebApplicationFactory.Crear();
        var autorizador = fabrica.Services.GetRequiredService<IAuthorizationService>();

        // Act
        var resultado = await autorizador.AuthorizeAsync(
            usuario,
            resource: null,
            PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna);

        // Assert
        resultado.Succeeded.Should().Be(esperado);
    }

    // Fail-fast JWT: fuera de Development/Testing, arrancar MS-POS sin Keycloak:Authority lanza InvalidOperationException.
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ArranqueJwt_FueraDeDevelopmentYTestingSinAuthority_LanzaInvalidOperationException(string entorno)
    {
        // Arrange
        using var fabricaBase = PostulacionesWebApplicationFactory.Crear();
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment(entorno);
            constructor.UseSetting("Keycloak:Authority", string.Empty);
        });

        // Act
        var accion = () => fabrica.CreateClient();

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    // Fail-fast JWT: en Development y Testing permite arrancar sin Authority; en Production arranca cuando Authority está configurada.
    [Theory]
    [InlineData("Development", "")]
    [InlineData("Testing", "")]
    [InlineData("Production", AuthorityDocker)]
    public void ArranqueJwt_ConAuthorityOEntornoPermitido_ArrancaCorrectamente(
        string entorno,
        string authority)
    {
        // Arrange
        using var fabricaBase = PostulacionesWebApplicationFactory.Crear();
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment(entorno);
            constructor.UseSetting("Keycloak:Authority", authority);
            constructor.UseSetting("Keycloak:RequireHttpsMetadata", "false");
        });

        // Act
        var accion = () =>
        {
            using var cliente = fabrica.CreateClient();
            return cliente.BaseAddress;
        };

        // Assert
        accion.Should().NotThrow().Subject.Should().NotBeNull();
    }

    private static ClaimsPrincipal CrearPrincipalConClaimPermissions(string valorClaimPermissions)
        => new(new ClaimsIdentity(
            [
                new Claim("sub", "11111111-1111-4111-8111-111111111111"),
                new Claim(EvaluadorPermisosPbac.ClaimPermissions, valorClaimPermissions)
            ],
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles"));

    private static (JsonWebTokenHandler Manejador, TokenValidationParameters Parametros, string Token)
        CrearEscenarioValidacionJwt(string emisorDelToken)
    {
        var opciones = ObtenerOpcionesJwtBearer(AuthorityDocker, IssuerPublico, AudienciaPostulaciones);
        var claveSimetrica = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ClavePruebaHs256));
        var parametros = opciones.TokenValidationParameters.Clone();
        parametros.ValidAudience = opciones.Audience;
        parametros.IssuerSigningKey = claveSimetrica;
        parametros.ValidateLifetime = false;

        var manejador = new JsonWebTokenHandler();
        var token = manejador.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisorDelToken,
            Audience = AudienciaPostulaciones,
            Subject = new ClaimsIdentity([new Claim("sub", "11111111-1111-4111-8111-111111111111")]),
            IssuedAt = _fechaEmisionFijaUtc,
            NotBefore = _fechaEmisionFijaUtc,
            Expires = _fechaEmisionFijaUtc.AddMinutes(15),
            SigningCredentials = new SigningCredentials(claveSimetrica, SecurityAlgorithms.HmacSha256)
        });

        return (manejador, parametros, token);
    }

    private static JwtBearerOptions ObtenerOpcionesJwtBearer(
        string? authority,
        string? issuer = null,
        string? audience = null)
    {
        using var fabricaBase = PostulacionesWebApplicationFactory.Crear();
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseSetting("Keycloak:Authority", authority ?? string.Empty);
            constructor.UseSetting("Keycloak:Issuer", issuer ?? string.Empty);
            constructor.UseSetting("Keycloak:Audience", audience ?? string.Empty);
            constructor.UseSetting("Keycloak:RequireHttpsMetadata", "false");
        });

        return fabrica.Services
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }
}
