using System.Security.Claims;
using Ascenso.Plataforma.Api.Seguridad;
using FluentAssertions;

namespace Ascenso.Plataforma.IntegrationTests.Seguridad;

public sealed class SeguridadPlataformaTests
{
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
}
