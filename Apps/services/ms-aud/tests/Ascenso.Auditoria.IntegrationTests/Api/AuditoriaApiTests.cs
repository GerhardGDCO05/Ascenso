using System.Net;
using System.Net.Http.Json;
using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Api;

/// <summary>
/// Verifica la API de la bitácora (HU-35B): autorización PBAC <c>auditoria:leer</c>,
/// validación de la paginación y ausencia de rutas de modificación.
/// </summary>
public sealed class AuditoriaApiTests : IDisposable
{
    private readonly IRegistroAuditoriaLectura _lectura = Substitute.For<IRegistroAuditoriaLectura>();
    private readonly FabricaApiAuditoria _fabrica;

    public AuditoriaApiTests()
    {
        _lectura.BuscarAsync(Arg.Any<FiltroRegistrosAuditoria>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<RegistroAuditoriaDto>([], 1, 20, 0));
        _lectura.ObtenerTramoAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<RegistroAuditoria>());
        _fabrica = new FabricaApiAuditoria(servicios => servicios.Replace(ServiceDescriptor.Scoped(_ => _lectura)));
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder401_Cuando_NoHayUsuarioAutenticado()
    {
        using var cliente = _fabrica.CreateClient();

        var respuesta = await cliente.GetAsync(new Uri("/api/v1/auditoria/registros", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElUsuarioNoTieneElPermisoAuditoriaLeer()
    {
        using var cliente = CrearCliente(roles: "COORDINADOR_PROGRAMA", permisos: "convocatorias:leer");

        var respuesta = await cliente.GetAsync(new Uri("/api/v1/auditoria/registros", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_DevolverLaPagina_Cuando_ElAuditorInternoConsultaConFiltros()
    {
        using var cliente = CrearCliente(roles: "AUDITOR_INTERNO", permisos: "auditoria:leer");
        var becaId = Guid.NewGuid();

        var respuesta = await cliente.GetAsync(new Uri($"/api/v1/auditoria/registros?becaId={becaId}&pagina=1&tamanoPagina=20", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var pagina = await respuesta.Content.ReadFromJsonAsync<PaginaResultado<RegistroAuditoriaDto>>();
        Assert.NotNull(pagina);
        await _lectura.Received(1).BuscarAsync(
            Arg.Is<FiltroRegistrosAuditoria>(f => f.BecaId == becaId), 1, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder400ConProblemDetails_Cuando_ElTamanoDePaginaExcedeElMaximo()
    {
        using var cliente = CrearCliente(roles: "DIRECCION", permisos: "auditoria:leer");

        var respuesta = await cliente.GetAsync(new Uri("/api/v1/auditoria/registros?tamanoPagina=500", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("CONSULTA_INVALIDA", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_InformarLaIntegridad_Cuando_DireccionVerificaLaCadena()
    {
        using var cliente = CrearCliente(roles: "DIRECCION", permisos: "auditoria:leer");

        var respuesta = await cliente.GetAsync(new Uri("/api/v1/auditoria/integridad", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("\"esIntegra\":true", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    [InlineData("POST")]
    public async Task Debe_NoExponerRutasDeModificacion_Cuando_SeIntentaEditarLaBitacora(string metodo)
    {
        using var cliente = CrearCliente(roles: "DIRECCION", permisos: "auditoria:leer");
        using var solicitud = new HttpRequestMessage(new HttpMethod(metodo), new Uri("/api/v1/auditoria/registros", UriKind.Relative));

        var respuesta = await cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
    }

    private HttpClient CrearCliente(string roles, string permisos)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, roles);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        return cliente;
    }
}
