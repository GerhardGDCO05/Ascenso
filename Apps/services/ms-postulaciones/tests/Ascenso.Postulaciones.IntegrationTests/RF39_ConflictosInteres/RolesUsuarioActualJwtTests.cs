using System.Security.Claims;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Domain.Comun;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Ascenso.Postulaciones.IntegrationTests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Adaptador RolesUsuarioActualJwt — extracción y validación de roles desde el principal JWT.
public sealed class RolesUsuarioActualJwtTests
{
    private static RolesUsuarioActualJwt CrearSut(HttpContext? httpContext = null)
        => new(new HttpContextAccessor { HttpContext = httpContext });

    private static DefaultHttpContext CrearContextoAutenticado(params Claim[] claims)
        => new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                claims,
                authenticationType: "Bearer",
                nameType: "sub",
                roleType: "roles"))
        };

    // HU 39.1 (RF-39 / RN-POS-06): Constructor rechaza IHttpContextAccessor nulo.
    [Fact]
    public void Constructor_ConHttpContextAccessorNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => new RolesUsuarioActualJwt(null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): TieneRol rechaza nombres de rol nulos, vacíos o con solo espacios.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TieneRol_ConNombreDeRolNuloOVacio_LanzaArgumentException(string? rolInvalido)
    {
        // Arrange
        var sut = CrearSut(new DefaultHttpContext());

        // Act
        var accion = () => sut.TieneRol(rolInvalido!);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Detecta roles declarados en claim "roles" o ClaimTypes.Role recortando espacios y retorna false si no existe.
    [Theory]
    [InlineData("COORDINADOR_PROGRAMA", true)]
    [InlineData("  COORDINADOR_PROGRAMA  ", true)]
    [InlineData("MIEMBRO_COMITE", true)]
    [InlineData("DIRECCION", false)]
    public void TieneRol_ConUsuarioAutenticadoYClaimsDeRol_RetornaResultadoEsperado(
        string rolConsultado,
        bool resultadoEsperado)
    {
        // Arrange
        var contexto = CrearContextoAutenticado(
            new Claim("sub", UuidV7.Nuevo().ToString()),
            new Claim("roles", "COORDINADOR_PROGRAMA"),
            new Claim(ClaimTypes.Role, "MIEMBRO_COMITE"));
        var sut = CrearSut(contexto);

        // Act
        var tieneRol = sut.TieneRol(rolConsultado);

        // Assert
        tieneRol.Should().Be(resultadoEsperado);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Sin HttpContext activo retorna false de forma segura (fail-closed).
    [Fact]
    public void TieneRol_SinHttpContextActivo_RetornaFalse()
    {
        // Arrange
        var sut = CrearSut(httpContext: null);

        // Act
        var tieneRol = sut.TieneRol("COORDINADOR_PROGRAMA");

        // Assert
        tieneRol.Should().BeFalse();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Con identidad no autenticada retorna false aunque contenga claims de rol.
    [Fact]
    public void TieneRol_ConUsuarioNoAutenticado_RetornaFalse()
    {
        // Arrange
        var contexto = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("roles", "COORDINADOR_PROGRAMA")]))
        };
        var sut = CrearSut(contexto);

        // Act
        var tieneRol = sut.TieneRol("COORDINADOR_PROGRAMA");

        // Assert
        tieneRol.Should().BeFalse();
    }
}
