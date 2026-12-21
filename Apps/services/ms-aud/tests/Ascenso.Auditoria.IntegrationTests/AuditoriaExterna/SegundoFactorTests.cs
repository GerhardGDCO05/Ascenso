using System.Security.Claims;
using Ascenso.Auditoria.Api.Seguridad;

namespace Ascenso.Auditoria.IntegrationTests.AuditoriaExterna;

public sealed class SegundoFactorTests
{
    [Theory]
    [InlineData("amr", "[\"pwd\",\"totp\"]")]
    [InlineData("amr", "pwd otp")]
    [InlineData("amr", "mfa")]
    [InlineData("acr", "urn:ascenso:loa:2fa")]
    [InlineData("acr", "AAL2")]
    public void Debe_Aceptar_Cuando_ElTokenRegistraElSegundoFactor(string claim, string valor)
    {
        Assert.True(Requiere2FAHandler.TieneSegundoFactor(Usuario(new Claim(claim, valor))));
    }

    [Theory]
    [InlineData("amr", "[\"pwd\"]")]
    [InlineData("amr", "totpx")]
    [InlineData("acr", "1")]
    public void Debe_Rechazar_Cuando_SoloHuboContrasena(string claim, string valor)
    {
        Assert.False(Requiere2FAHandler.TieneSegundoFactor(Usuario(new Claim(claim, valor))));
    }

    [Fact]
    public void Debe_Rechazar_Cuando_NoHayClaims()
    {
        Assert.False(Requiere2FAHandler.TieneSegundoFactor(Usuario()));
    }

    private static ClaimsPrincipal Usuario(params Claim[] claims) => new(new ClaimsIdentity(claims, "Prueba"));
}
