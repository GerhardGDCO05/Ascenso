using System.Security.Claims;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Domain.Comun;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Ascenso.Postulaciones.IntegrationTests.RF39_ConflictosInteres;

// RF-39 / RF-37 (HU 37.1, HU 39.1 y HU 39.2): Adaptador PermisosUsuarioActualJwt — extracción PBAC y validación fail-closed desde el JWT.
public sealed class PermisosUsuarioActualJwtTests
{
    private static PermisosUsuarioActualJwt CrearSut(HttpContext? httpContext = null)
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

    // HU 37.1 (RF-39 / RN-POS-06): Constructor rechaza IHttpContextAccessor nulo.
    [Fact]
    public void Constructor_ConHttpContextAccessorNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => new PermisosUsuarioActualJwt(null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 37.1 (RF-39 / RN-POS-06): TienePermiso rechaza códigos nulos, vacíos o con solo espacios.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TienePermiso_ConCodigoNuloOVacio_LanzaArgumentException(string? permisoInvalido)
    {
        // Arrange
        var sut = CrearSut(new DefaultHttpContext());

        // Act
        var accion = () => sut.TienePermiso(permisoInvalido!);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 37.1 (RF-39 / RN-POS-06): Sin HttpContext activo retorna false de forma segura (fail-closed).
    [Fact]
    public void TienePermiso_SinHttpContextActivo_RetornaFalse()
    {
        // Arrange
        var sut = CrearSut(httpContext: null);

        // Act
        var permitido = sut.TienePermiso("conflictos_interes:gestionar");

        // Assert
        permitido.Should().BeFalse();
    }

    // HU 37.1 (RF-39 / RN-POS-06): Con identidad no autenticada retorna false aunque contenga claims de permiso.
    [Fact]
    public void TienePermiso_ConUsuarioNoAutenticado_RetornaFalse()
    {
        // Arrange
        var contexto = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(EvaluadorPermisosPbac.ClaimPermissions, "conflictos_interes:gestionar")]))
        };
        var sut = CrearSut(contexto);

        // Act
        var permitido = sut.TienePermiso("conflictos_interes:gestionar");

        // Assert
        permitido.Should().BeFalse();
    }

    // HU 37.1 (RF-39): Reconoce permisos en formato plano, múltiple, arreglo JSON y listas delimitadas por coma o espacio.
    [Theory]
    [InlineData("conflictos_interes:gestionar", "conflictos_interes:gestionar", true)]
    [InlineData("  CONFLICTOS_INTERES:GESTIONAR  ", "conflictos_interes:gestionar", true)]
    [InlineData("[\"comites:gestionar\",\"EVALUACIONES:CALIFICAR\"]", "evaluaciones:calificar", true)]
    [InlineData("comites:gestionar, evaluaciones:consolidar", "evaluaciones:consolidar", true)]
    [InlineData("comites:gestionar evaluaciones:consolidar", "comites:gestionar", true)]
    [InlineData("evaluaciones:registrar_propia", "evaluaciones:calificar", false)]
    public void TienePermiso_ConUsuarioAutenticadoYFormatosDeClaimPermissions_RetornaResultadoEsperado(
        string valorClaim,
        string permisoConsultado,
        bool resultadoEsperado)
    {
        // Arrange
        var contexto = CrearContextoAutenticado(
            new Claim("sub", UuidV7.Nuevo().ToString()),
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, valorClaim));
        var sut = CrearSut(contexto);

        // Act
        var permitido = sut.TienePermiso(permisoConsultado);

        // Assert
        permitido.Should().Be(resultadoEsperado);
    }

    // HU 37.1 (RF-39): Reconoce permisos distribuidos en múltiples claims permissions independientes.
    [Fact]
    public void TienePermiso_ConMultiplesClaimsPermissions_RetornaTrueParaPermisosPresentes()
    {
        // Arrange
        var contexto = CrearContextoAutenticado(
            new Claim("sub", UuidV7.Nuevo().ToString()),
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "evaluaciones:calificar"),
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "comites:gestionar"));
        var sut = CrearSut(contexto);

        // Act & Assert
        sut.TienePermiso("evaluaciones:calificar").Should().BeTrue();
        sut.TienePermiso("comites:gestionar").Should().BeTrue();
        sut.TienePermiso("conflictos_interes:gestionar").Should().BeFalse();
    }

    // HU 37.1 (RF-39): Rechaza tokens que únicamente portan claims de roles legados sin claim permissions.
    [Fact]
    public void TienePermiso_SoloConRolesLegadosYSinPermissions_RetornaFalse()
    {
        // Arrange
        var contexto = CrearContextoAutenticado(
            new Claim("sub", UuidV7.Nuevo().ToString()),
            new Claim("roles", "COORDINADOR_PROGRAMA"),
            new Claim(ClaimTypes.Role, "DIRECCION"));
        var sut = CrearSut(contexto);

        // Act
        var permitido = sut.TienePermiso("conflictos_interes:gestionar");

        // Assert
        permitido.Should().BeFalse();
    }
}
