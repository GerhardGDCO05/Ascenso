using System.Security.Claims;
using System.Text;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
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

    // Seguridad S2S (fail-closed): con ClientesInternosPermitidos vacío rechaza cualquier JWT, incluido usuario final; solo permite clientes explícitos.
    [Fact]
    public async Task PoliticaServicioInterno_ConListaVacia_FallaCerradoYRechazaUsuarioFinalYAceptaClientePermitido()
    {
        // Arrange
        var usuarioPostulante = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("sub", "11111111-1111-4111-8111-111111111111"),
                new Claim("roles", "POSTULANTE"),
                new Claim("azp", "ascenso-web")
            ],
            authenticationType: PlataformaWebApplicationFactory.EsquemaAutenticacionPrueba));
        var clienteS2S = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("sub", "22222222-2222-4222-8222-222222222222"),
                new Claim("client_id", "ms-bec-internal")
            ],
            authenticationType: PlataformaWebApplicationFactory.EsquemaAutenticacionPrueba));

        using var fabricaListaVacia = PlataformaWebApplicationFactory.Crear(configurarServicios: servicios =>
        {
            PlataformaWebApplicationFactory.ReemplazarServicio(
                servicios,
                new OpcionesSeguridadPlataforma
                {
                    ExigirAutenticacionContratosInternos = true,
                    ClientesInternosPermitidos = []
                });
        });
        using var fabricaAllowlist = PlataformaWebApplicationFactory.Crear(configurarServicios: servicios =>
        {
            PlataformaWebApplicationFactory.ReemplazarServicio(
                servicios,
                new OpcionesSeguridadPlataforma
                {
                    ExigirAutenticacionContratosInternos = true,
                    ClientesInternosPermitidos = ["ms-bec-internal"]
                });
        });

        var autorizadorListaVacia = fabricaListaVacia.Services.GetRequiredService<IAuthorizationService>();
        var autorizadorAllowlist = fabricaAllowlist.Services.GetRequiredService<IAuthorizationService>();

        // Act
        var resPostulanteListaVacia = await autorizadorListaVacia.AuthorizeAsync(
            usuarioPostulante, resource: null, PoliticasPermisosPlataforma.ServicioInterno);
        var resS2SListaVacia = await autorizadorListaVacia.AuthorizeAsync(
            clienteS2S, resource: null, PoliticasPermisosPlataforma.ServicioInterno);
        var resPostulanteAllowlist = await autorizadorAllowlist.AuthorizeAsync(
            usuarioPostulante, resource: null, PoliticasPermisosPlataforma.ServicioInterno);
        var resS2SAllowlist = await autorizadorAllowlist.AuthorizeAsync(
            clienteS2S, resource: null, PoliticasPermisosPlataforma.ServicioInterno);

        // Assert
        resPostulanteListaVacia.Succeeded.Should().BeFalse();
        resS2SListaVacia.Succeeded.Should().BeFalse();
        resPostulanteAllowlist.Succeeded.Should().BeFalse();
        resS2SAllowlist.Succeeded.Should().BeTrue();
    }

    // Seguridad S2S: bypass ExigirAutenticacionContratosInternos=false solo funciona en Development/Testing y se ignora en Production/Staging.
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Testing", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public async Task PoliticaServicioInterno_BypassContratosInternos_SoloOperaEnDevelopmentYTesting(
        string entorno,
        bool esperado)
    {
        // Arrange
        var usuarioAnonimo = new ClaimsPrincipal(new ClaimsIdentity());
        using var fabricaBase = PlataformaWebApplicationFactory.Crear(configurarServicios: servicios =>
        {
            PlataformaWebApplicationFactory.ReemplazarServicio(
                servicios,
                new OpcionesSeguridadPlataforma
                {
                    ExigirAutenticacionContratosInternos = false,
                    ClientesInternosPermitidos = []
                });
        });
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment(entorno);
            constructor.UseSetting("Keycloak:Authority", AuthorityDocker);
            constructor.UseSetting("Keycloak:Audience", AudienciaPlataforma);
        });
        var autorizador = fabrica.Services.GetRequiredService<IAuthorizationService>();

        // Act
        var resultado = await autorizador.AuthorizeAsync(
            usuarioAnonimo,
            resource: null,
            PoliticasPermisosPlataforma.ServicioInterno);

        // Assert
        resultado.Succeeded.Should().Be(esperado);
    }

    // Fail-fast JWT: fuera de Development/Testing, arrancar sin Keycloak:Authority o sin Keycloak:Audience lanza InvalidOperationException.
    [Theory]
    [InlineData("Production", "", AudienciaPlataforma)]
    [InlineData("Production", AuthorityDocker, "")]
    [InlineData("Staging", "", "")]
    public void ArranqueJwt_FueraDeDevelopmentYTestingSinAuthorityOAudience_LanzaInvalidOperationException(
        string entorno,
        string authority,
        string audience)
    {
        // Arrange
        using var fabricaBase = PlataformaWebApplicationFactory.Crear();
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment(entorno);
            constructor.UseSetting("Keycloak:Authority", authority);
            constructor.UseSetting("Keycloak:Audience", audience);
        });

        // Act
        var accion = () => fabrica.CreateClient();

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    // Fail-fast JWT: en Development y Testing permite arrancar sin Authority/Audience; en Production arranca si ambos están definidos.
    [Theory]
    [InlineData("Development", "", "")]
    [InlineData("Testing", "", "")]
    [InlineData("Production", AuthorityDocker, AudienciaPlataforma)]
    public void ArranqueJwt_ConConfiguracionValidaOEntornoPermitido_ArrancaCorrectamente(
        string entorno,
        string authority,
        string audience)
    {
        // Arrange
        using var fabricaBase = PlataformaWebApplicationFactory.Crear();
        using var fabrica = fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment(entorno);
            constructor.UseSetting("Keycloak:Authority", authority);
            constructor.UseSetting("Keycloak:Audience", audience);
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
