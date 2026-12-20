using System.Security.Claims;
using Ascenso.Programas.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Programas.IntegrationTests.Seguridad;

public sealed class ManejadorRequisitoPermisoTests
{
    [Theory]
    [InlineData(PermisosConvocatoria.Publicar)]
    [InlineData(PermisosPrograma.Leer)]
    [InlineData(PermisosPrograma.AsignarCupos)]
    [InlineData(PermisosUniversidad.Leer)]
    public async Task Debe_AutorizarCuandoPermisoEsElementoDelArreglo(string permiso)
    {
        var contexto = CrearContexto(permiso, permiso);

        await new ManejadorRequisitoPermiso().HandleAsync(contexto);

        Assert.True(contexto.HasSucceeded);
    }

    [Theory]
    [InlineData("[\"convocatorias:publicar\"]")]
    [InlineData("convocatorias:leer,convocatorias:publicar")]
    public async Task Debe_RechazarCuandoPermisosNoSonElementosDelArreglo(string valor)
    {
        var contexto = CrearContexto(valor, PermisosConvocatoria.Publicar);

        await new ManejadorRequisitoPermiso().HandleAsync(contexto);

        Assert.False(contexto.HasSucceeded);
    }

    private static AuthorizationHandlerContext CrearContexto(string valorPermiso, string permisoRequerido)
    {
        var identidad = new ClaimsIdentity(
            [new Claim(PermisosConvocatoria.ClaimPermisos, valorPermiso)],
            "prueba");

        return new AuthorizationHandlerContext(
            [new RequisitoPermiso(permisoRequerido)],
            new ClaimsPrincipal(identidad),
            resource: null);
    }
}
