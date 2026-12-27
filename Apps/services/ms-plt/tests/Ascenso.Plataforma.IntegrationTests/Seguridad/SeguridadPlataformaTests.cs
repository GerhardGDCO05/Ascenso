using System.Security.Claims;
using System.Text;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Plataforma.IntegrationTests.Seguridad;

// RF-37 (RN-PLT-01): Verificación de 2FA (amr/acr), permisos PBAC y configuración JwtBearer (Authority/Issuer).
public sealed class SeguridadPlataformaTests
{
    private const string AuthorityDocker = "http://keycloak:8080/realms/ascenso";
    private const string IssuerPublico = "http://localhost:8080/realms/ascenso";
    private const string AudienciaPlataforma = "ascenso-api";
    private const string ClavePruebaHs256 = "clave-simetrica-pruebas-jwt-ms-plt-con-mas-de-32-bytes-2026!";
    private static readonly DateTime _fechaEmisionFijaUtc = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    // RN-PLT-01: Evalúa claims amr y acr emitidos por Keycloak para exigir segundo factor.
    [Theory]
    [InlineData("amr", "otp", true)]
    [InlineData("amr", "totp", true)]
    [InlineData("amr", "[\"pwd\",\"totp\"]", true)]
    [InlineData("acr", "2fa", true)]
    [InlineData("acr", "urn:ascenso:loa:2fa", true)]
    [InlineData("amr", "pwd", false)]
    [InlineData("acr", "aal1", false)]
    public void TieneSegundoFactorActivo_EvaluaClaimsAmrYAcrDeKeycloak(
        string tipoClaim,
        string valorClaim,
        bool esperado)
    {
        // Arrange
        var usuario = new ClaimsPrincipal(new ClaimsIdentity([new Claim(tipoClaim, valorClaim)], "TestJwt"));

        // Act
        var resultado = VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(usuario);

        // Assert
        resultado.Should().Be(esperado);
    }

    // RF-37: Evalúa el claim permissions en formato recurso:accion (plano o arreglo JSON).
    [Theory]
    [InlineData("roles:gestionar", "roles:gestionar", true)]
    [InlineData("[\"roles:gestionar\",\"usuarios:asignar_roles\"]", "roles:gestionar", true)]
    [InlineData("usuarios:asignar_roles", "roles:gestionar", false)]
    public void TienePermiso_EvaluaClaimPermissionsEnFormatoRecursoAccion(
        string valorClaim,
        string permisoRequerido,
        bool esperado)
    {
        // Arrange
        var usuario = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("permissions", valorClaim)], "TestJwt"));

        // Act
        var resultado = PoliticasPermisosPlataforma.TienePermiso(usuario, permisoRequerido);

        // Assert
        resultado.Should().Be(esperado);
    }

    // Brecha 2 (Docker): Cuando Keycloak:Issuer está configurado, JwtBearer usa Authority para metadatos e Issuer como ValidIssuer.
    [Fact]
    public void ConfiguracionJwtBearer_ConKeycloakIssuerConfiguradoEnDocker_UsaIssuerComoValidIssuerSeparadoDeAuthority()
    {
        // Arrange
        const string authorityConEspacios = $"  {AuthorityDocker}  ";
        const string issuerConEspacios = $"  {IssuerPublico}  ";
        const string audienceConEspacios = $"  {AudienciaPlataforma}  ";

        // Act
        var opciones = ObtenerOpcionesJwtBearer(authorityConEspacios, issuerConEspacios, audienceConEspacios);

        // Assert
        opciones.Authority.Should().Be(AuthorityDocker);
        opciones.Audience.Should().Be(AudienciaPlataforma);
        opciones.MapInboundClaims.Should().BeFalse();
        opciones.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
        opciones.TokenValidationParameters.ValidIssuer.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateAudience.Should().BeTrue();
    }

    // Brecha 2 (retrocompatibilidad): Si Keycloak:Issuer está vacío, mantiene el emisor válido sobre Keycloak:Authority.
    [Fact]
    public void ConfiguracionJwtBearer_SinKeycloakIssuer_UsaAuthorityComoValidIssuer()
    {
        // Arrange
        const string issuerVacio = "";

        // Act
        var opciones = ObtenerOpcionesJwtBearer(IssuerPublico, issuerVacio, AudienciaPlataforma);

        // Assert
        opciones.Authority.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
        opciones.TokenValidationParameters.ValidIssuer.Should().Be(IssuerPublico);
        opciones.TokenValidationParameters.ValidateAudience.Should().BeTrue();
    }

    // Brecha 2 (entorno sin Keycloak): Sin Authority ni Issuer, mantiene ValidateIssuer desactivado.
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

    // Brecha 2 (validación JWT): En Docker con Authority interna e Issuer público, acepta un token emitido para el emisor público.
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

    // Brecha 2 (validación JWT): En Docker con Authority interna e Issuer público, rechaza un token con el emisor interno del contenedor.
    [Fact]
    public async Task ValidarTokenJwt_ConAuthorityInternaYKeycloakIssuerPublico_RechazaTokenDelEmisorInterno()
    {
        // Arrange
        var (manejador, parametros, token) = CrearEscenarioValidacionJwt(AuthorityDocker);

        // Act
        var resultado = await manejador.ValidateTokenAsync(token, parametros);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Exception.Should().BeOfType<SecurityTokenInvalidIssuerException>();
    }

    private static (JsonWebTokenHandler Manejador, TokenValidationParameters Parametros, string Token)
        CrearEscenarioValidacionJwt(string emisorDelToken)
    {
        var opciones = ObtenerOpcionesJwtBearer(AuthorityDocker, IssuerPublico, AudienciaPlataforma);
        var claveSimetrica = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ClavePruebaHs256));
        var parametros = opciones.TokenValidationParameters.Clone();
        parametros.ValidAudience = opciones.Audience;
        parametros.IssuerSigningKey = claveSimetrica;
        parametros.ValidateLifetime = false;

        var manejador = new JsonWebTokenHandler();
        var token = manejador.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisorDelToken,
            Audience = AudienciaPlataforma,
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
        using var fabricaBase = PlataformaWebApplicationFactory.Crear();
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
