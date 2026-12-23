using System.Net;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Api;

/// <summary>
/// Verifica la vista del becario (HU-28A): solo con el permiso <c>historial:leer_propio</c>
/// y el claim <c>postulante_id</c> se accede, y siempre al historial propio.
/// </summary>
public sealed class HistorialApiTests : IDisposable
{
    private const string Ruta = "/api/v1/historial/mi-historial";

    private readonly IHistorialBecarioLectura _lectura = Substitute.For<IHistorialBecarioLectura>();
    private readonly FabricaApiAuditoria _fabrica;

    public HistorialApiTests()
    {
        _lectura.ObtenerPorPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<HechoHistorialDto>([], 1, 50, 0));
        _fabrica = new FabricaApiAuditoria(servicios => servicios.Replace(ServiceDescriptor.Scoped(_ => _lectura)));
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder401_Cuando_NoHayUsuarioAutenticado()
    {
        using var cliente = _fabrica.CreateClient();

        var respuesta = await cliente.GetAsync(new Uri(Ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElUsuarioNoTieneElPermisoLeerPropio()
    {
        using var cliente = CrearCliente("auditoria:leer", Guid.NewGuid().ToString());

        var respuesta = await cliente.GetAsync(new Uri(Ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElUsuarioNoTienePostulanteEnElToken()
    {
        using var cliente = CrearCliente("historial:leer_propio", postulante: null);

        var respuesta = await cliente.GetAsync(new Uri(Ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_ConsultarElPostulanteDelToken_Cuando_ElBecarioPideSuHistorial()
    {
        var propio = Guid.NewGuid();
        using var cliente = CrearCliente("historial:leer_propio", propio.ToString());

        var respuesta = await cliente.GetAsync(new Uri($"{Ruta}?postulanteId={Guid.NewGuid()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await _lectura.Received(1).ObtenerPorPostulanteAsync(propio, null, 1, 50, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder405_Cuando_SeIntentaModificarElHistorial()
    {
        using var cliente = CrearCliente("historial:leer_propio", Guid.NewGuid().ToString());

        var respuesta = await cliente.DeleteAsync(new Uri(Ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
    }

    private HttpClient CrearCliente(string permisos, string? postulante)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, "BECARIO");
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        if (postulante is not null)
        {
            cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPostulante, postulante);
        }

        return cliente;
    }
}
