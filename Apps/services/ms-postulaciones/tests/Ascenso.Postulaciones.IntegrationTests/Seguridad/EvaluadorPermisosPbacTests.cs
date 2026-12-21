using System.Security.Claims;
using Ascenso.Postulaciones.Api.Seguridad;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Seguridad;

// RF-37 (HU 37.1): Evaluador PBAC compartido — parseo del claim permissions, evaluación compuesta OR y prioridad de usuario autenticado.
public sealed class EvaluadorPermisosPbacTests
{
    private static ClaimsPrincipal CrearPrincipalAutenticado(params Claim[] claims)
        => new(new ClaimsIdentity(claims, authenticationType: "TestJwt", nameType: "sub", roleType: "roles"));

    private static ClaimsPrincipal CrearPrincipalAnonimo(params Claim[] claims)
        => new(new ClaimsIdentity(claims));

    private static async Task<AuthorizationResult> EvaluarPoliticaAsync(
        ClaimsPrincipal usuario,
        params string[] permisosRequeridos)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddAuthorization(opciones =>
            opciones.AddPolicy("PoliticaPruebaPbac", policy => policy.RequerirAlgunoDePermisos(permisosRequeridos)));

        await using var proveedor = servicios.BuildServiceProvider();
        var servicioAutorizacion = proveedor.GetRequiredService<IAuthorizationService>();
        return await servicioAutorizacion.AuthorizeAsync(usuario, resource: null, "PoliticaPruebaPbac");
    }

    // HU 37.1 (RF-37): TienePermiso valida argumentos obligatorios.
    [Fact]
    public void TienePermiso_ConUsuarioNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => EvaluadorPermisosPbac.TienePermiso(null!, "rubricas:gestionar");

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 37.1 (RF-37): TienePermiso rechaza códigos de permiso nulos, vacíos o en blanco.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TienePermiso_ConPermisoRequeridoInvalido_LanzaArgumentException(string? permisoInvalido)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado();

        // Act
        var accion = () => EvaluadorPermisosPbac.TienePermiso(usuario, permisoInvalido!);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 37.1 (RF-37): Claim plano exacto concede acceso normalizando mayúsculas y espacios.
    [Theory]
    [InlineData("rubricas:gestionar", "rubricas:gestionar")]
    [InlineData("  RUBRICAS:GESTIONAR  ", "rubricas:gestionar")]
    [InlineData("rubricas:gestionar", "  RUBRICAS:GESTIONAR  ")]
    public void TienePermiso_ConClaimPlanoYNormalizacion_RetornaTrue(string valorClaim, string permisoConsultado)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(new Claim(EvaluadorPermisosPbac.ClaimPermissions, valorClaim));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, permisoConsultado);

        // Assert
        permitido.Should().BeTrue();
    }

    // HU 37.1 (RF-37): Múltiples claims independientes permissions se evalúan de forma acumulada.
    [Fact]
    public void TienePermiso_ConMultiplesClaimsIndependientes_RetornaTrue()
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "comites:gestionar"),
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "  EVALUACIONES:CONSOLIDAR  "));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "evaluaciones:consolidar");

        // Assert
        permitido.Should().BeTrue();
    }

    // HU 37.1 (RF-37): Arreglo JSON válido en claim permissions se parsea normalizado a minúsculas.
    [Fact]
    public void TienePermiso_ConArregloJson_RetornaTrue()
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "[\"comites:gestionar\",\"EVALUACIONES:CALIFICAR\"]"));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "evaluaciones:calificar");

        // Assert
        permitido.Should().BeTrue();
    }

    // HU 37.1 (RF-37): Listas delimitadas por coma o espacio se parsean correctamente.
    [Theory]
    [InlineData("comites:gestionar, asignaciones:autorizar_excepcion")]
    [InlineData("comites:gestionar asignaciones:autorizar_excepcion")]
    public void TienePermiso_ConListaDelimitada_RetornaTrue(string valorClaim)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(new Claim(EvaluadorPermisosPbac.ClaimPermissions, valorClaim));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "asignaciones:autorizar_excepcion");

        // Assert
        permitido.Should().BeTrue();
    }

    // HU 37.1 (RF-37): JSON malformado aplica respaldo delimitado cuando el token está separado limpiamente.
    [Fact]
    public void TienePermiso_ConJsonMalformadoYTokenDelimitadoValido_AplicaRespaldoYRetornaTrue()
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "[invalido, conflictos_interes:gestionar"));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "conflictos_interes:gestionar");

        // Assert
        permitido.Should().BeTrue();
    }

    // HU 37.1 (RF-37): Entradas vacías, arreglos vacíos o tokens malformados retornan false.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    [InlineData("[\"   \"]")]
    [InlineData("[rubricas:gestionar")]
    public void TienePermiso_ConClaimVacioOMalformado_RetornaFalse(string valorClaim)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(new Claim(EvaluadorPermisosPbac.ClaimPermissions, valorClaim));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "rubricas:gestionar");

        // Assert
        permitido.Should().BeFalse();
    }

    // HU 37.1 (RF-37): Roles legados sin claim permissions son rechazados (PBAC estricto).
    [Theory]
    [InlineData("COORDINADOR_PROGRAMA")]
    [InlineData("DIRECCION")]
    [InlineData("MIEMBRO_COMITE")]
    public void TienePermiso_ConRolLegadoSinClaimPermissions_RetornaFalse(string rolLegado)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(new Claim("roles", rolLegado));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "comites:gestionar");

        // Assert
        permitido.Should().BeFalse();
    }

    // HU 37.1 (RF-37): El permiso evaluaciones:registrar_propia NO satisface evaluaciones:calificar.
    [Fact]
    public void TienePermiso_ConEvaluacionesRegistrarPropiaFrenteACalificar_RetornaFalse()
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "evaluaciones:registrar_propia"));

        // Act
        var permitido = EvaluadorPermisosPbac.TienePermiso(usuario, "evaluaciones:calificar");

        // Assert
        permitido.Should().BeFalse();
    }

    // HU 37.1 (RF-37): TieneAlgunoDePermisos concede acceso si al menos uno de los permisos coincide y rechaza en caso contrario.
    [Theory]
    [InlineData("comites:gestionar", true)]
    [InlineData("asignaciones:autorizar_excepcion", true)]
    [InlineData("evaluaciones:registrar_propia", false)]
    [InlineData("evaluaciones:leer_resultados", false)]
    public void TieneAlgunoDePermisos_ConDistintosPermisosEnToken_RetornaResultadoEsperado(
        string permisoEnToken,
        bool resultadoEsperado)
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, permisoEnToken));

        // Act
        var permitido = EvaluadorPermisosPbac.TieneAlgunoDePermisos(
            usuario,
            "comites:gestionar",
            "asignaciones:autorizar_excepcion");

        // Assert
        permitido.Should().Be(resultadoEsperado);
    }

    // HU 37.1 (RF-37): TieneAlgunoDePermisos rechaza arreglo nulo, vacío o con elementos en blanco.
    [Fact]
    public void TieneAlgunoDePermisos_ConArgumentosInvalidos_LanzaExcepcion()
    {
        // Arrange
        var usuario = CrearPrincipalAutenticado(new Claim(EvaluadorPermisosPbac.ClaimPermissions, "comites:gestionar"));

        // Act & Assert
        var conUsuarioNulo = () => EvaluadorPermisosPbac.TieneAlgunoDePermisos(null!, "comites:gestionar");
        var conArregloNulo = () => EvaluadorPermisosPbac.TieneAlgunoDePermisos(usuario, null!);
        var conArregloVacio = () => EvaluadorPermisosPbac.TieneAlgunoDePermisos(usuario);
        var conElementoBlanco = () => EvaluadorPermisosPbac.TieneAlgunoDePermisos(usuario, "comites:gestionar", "   ");

        conUsuarioNulo.Should().Throw<ArgumentNullException>();
        conArregloNulo.Should().Throw<ArgumentNullException>();
        conArregloVacio.Should().Throw<ArgumentException>();
        conElementoBlanco.Should().Throw<ArgumentException>();
    }

    // HU 37.1 (RF-37): RequerirAlgunoDePermisos exige usuario autenticado (prioridad 401 sobre 403) y evalúa OR estricto de permisos.
    [Fact]
    public async Task RequerirAlgunoDePermisos_PriorizaAutenticacionYEvaluaOrEstricto()
    {
        // Arrange
        var politica = new AuthorizationPolicyBuilder()
            .RequerirAlgunoDePermisos("rubricas:gestionar", "evaluaciones:calificar")
            .Build();
        var anonimoConClaim = CrearPrincipalAnonimo(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "rubricas:gestionar"));
        var autenticadoConCalificar = CrearPrincipalAutenticado(
            new Claim("roles", "EVALUADOR_CUSTOM_OCP"),
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "evaluaciones:calificar"));
        var autenticadoConRegistrarPropia = CrearPrincipalAutenticado(
            new Claim(EvaluadorPermisosPbac.ClaimPermissions, "evaluaciones:registrar_propia"));

        // Act
        var resultadoAnonimo = await EvaluarPoliticaAsync(anonimoConClaim, "rubricas:gestionar", "evaluaciones:calificar");
        var resultadoAutorizado = await EvaluarPoliticaAsync(autenticadoConCalificar, "rubricas:gestionar", "evaluaciones:calificar");
        var resultadoDenegado = await EvaluarPoliticaAsync(autenticadoConRegistrarPropia, "rubricas:gestionar", "evaluaciones:calificar");

        // Assert
        politica.Requirements.Should().Contain(req => req is DenyAnonymousAuthorizationRequirement);
        resultadoAnonimo.Succeeded.Should().BeFalse();
        resultadoAnonimo.Failure!.FailedRequirements.Should().Contain(req => req is DenyAnonymousAuthorizationRequirement);
        resultadoAutorizado.Succeeded.Should().BeTrue();
        resultadoDenegado.Succeeded.Should().BeFalse();
    }

    // HU 37.1 (RF-37): RequerirAlgunoDePermisos valida builder y lista de permisos requeridos.
    [Fact]
    public void RequerirAlgunoDePermisos_ConArgumentosInvalidos_LanzaExcepcion()
    {
        // Arrange
        var builder = new AuthorizationPolicyBuilder();

        // Act & Assert
        var conBuilderNulo = () => EvaluadorPermisosPbac.RequerirAlgunoDePermisos(null!, "comites:gestionar");
        var conPermisosNulo = () => builder.RequerirAlgunoDePermisos(null!);
        var conPermisosVacio = () => builder.RequerirAlgunoDePermisos();
        var conElementoBlanco = () => builder.RequerirAlgunoDePermisos("comites:gestionar", "");

        conBuilderNulo.Should().Throw<ArgumentNullException>();
        conPermisosNulo.Should().Throw<ArgumentNullException>();
        conPermisosVacio.Should().Throw<ArgumentException>();
        conElementoBlanco.Should().Throw<ArgumentException>();
    }
}
