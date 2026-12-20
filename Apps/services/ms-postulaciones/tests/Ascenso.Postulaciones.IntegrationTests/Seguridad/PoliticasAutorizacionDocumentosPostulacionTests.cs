using System.Security.Claims;
using Ascenso.Postulaciones.Api.Seguridad;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Seguridad;

public sealed class PoliticasAutorizacionDocumentosPostulacionTests
{
    [Fact]
    public void TienePermiso_ConClaimPlanoExacto_RetornaTrue()
    {
        var usuario = CrearPrincipal(new Claim("permissions", "postulaciones:revisar_documentos"));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeTrue();
    }

    [Fact]
    public void TienePermiso_ConClaimEnArregloJson_RetornaTrue()
    {
        var usuario = CrearPrincipal(
            new Claim("permissions", "[\"convocatorias:leer\",\"POSTULACIONES:REVISAR_DOCUMENTOS\"]"));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeTrue();
    }

    [Theory]
    [InlineData("convocatorias:leer, postulaciones:revisar_documentos")]
    [InlineData("convocatorias:leer postulaciones:revisar_documentos")]
    public void TienePermiso_ConListaDelimitada_RetornaTrue(string valorClaim)
    {
        var usuario = CrearPrincipal(new Claim("permissions", valorClaim));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeTrue();
    }

    [Fact]
    public void TienePermiso_ConJsonInvalidoYTokenDelimitadoValido_AplicaRespaldoYRetornaTrue()
    {
        var usuario = CrearPrincipal(new Claim("permissions", "[invalido, postulaciones:revisar_documentos"));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeTrue();
    }

    [Fact]
    public void TienePermiso_ConJsonInvalidoYTokenMalformado_RetornaFalse()
    {
        var usuario = CrearPrincipal(new Claim("permissions", "[postulaciones:revisar_documentos"));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeFalse();
    }

    [Fact]
    public void TienePermiso_SoloConRolCoordinadorYSinClaimPermissions_RetornaFalse()
    {
        var usuario = CrearPrincipal(new Claim("roles", PoliticasAutorizacionRubricas.RolCoordinadorPrograma));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeFalse();
    }

    [Fact]
    public void TienePermiso_ConMultiplesClaimsIndependientes_RetornaTrue()
    {
        var usuario = CrearPrincipal(
            new Claim("permissions", "convocatorias:leer"),
            new Claim("permissions", "postulaciones:leer_todas"),
            new Claim("permissions", "  POSTULACIONES:REVISAR_DOCUMENTOS  "));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    [InlineData("[\"   \"]")]
    public void TienePermiso_ConClaimVacioOArregloVacio_RetornaFalse(string valorClaim)
    {
        var usuario = CrearPrincipal(new Claim("permissions", valorClaim));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeFalse();
    }

    [Fact]
    public void TienePermiso_ConOtroPermisoDePostulaciones_RetornaFalse()
    {
        var usuario = CrearPrincipal(new Claim("permissions", "postulaciones:leer_todas"));

        var permitido = PoliticasAutorizacionDocumentosPostulacion.TienePermiso(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

        permitido.Should().BeFalse();
    }

    private static ClaimsPrincipal CrearPrincipal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, authenticationType: "TestJwt", nameType: "sub", roleType: "roles"));
}
