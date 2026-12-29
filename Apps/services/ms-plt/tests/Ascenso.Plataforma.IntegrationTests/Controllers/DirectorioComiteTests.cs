using System.Net;
using System.Net.Http.Json;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

public sealed class DirectorioComiteTests
{
    [Theory]
    [InlineData(false, true, true, HttpStatusCode.Forbidden)]
    [InlineData(true, false, true, HttpStatusCode.Unauthorized)]
    [InlineData(true, true, false, HttpStatusCode.Forbidden)]
    [InlineData(true, true, true, HttpStatusCode.OK)]
    public async Task Consultar_ExigePermisoSegundoFactorYPrograma(bool permiso, bool otp, bool alcance, HttpStatusCode esperado)
    {
        var directorio = Substitute.For<IDirectorioComite>();
        var programa = Guid.NewGuid();
        using var fabrica = PlataformaWebApplicationFactory.Crear(configurarServicios: servicios =>
            PlataformaWebApplicationFactory.ReemplazarServicio(servicios, directorio));
        using var cliente = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, Guid.NewGuid(),
            permisos: [permiso ? "comites:gestionar" : "usuarios:asignar_roles"],
            claimsAdicionales: new Dictionary<string, string>
            {
                ["amr"] = otp ? "totp" : "password",
                ["programa_ids"] = (alcance ? programa : Guid.NewGuid()).ToString()
            });
        using var respuesta = await cliente.PostAsJsonAsync("/api/v1/directorio-comite/consultar", new { programaId = programa });
        respuesta.StatusCode.Should().Be(esperado);
        await directorio.Received(esperado == HttpStatusCode.OK ? 1 : 0)
            .ConsultarAsync(programa, null, Arg.Any<CancellationToken>());
    }
}
