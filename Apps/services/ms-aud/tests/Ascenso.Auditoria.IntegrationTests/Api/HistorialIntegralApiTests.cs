using System.Net;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Api;

/// <summary>
/// Verifica la vista de la Fundación (HU-28B): permiso <c>historial:leer</c> y
/// constancia de la consulta con el usuario del token.
/// </summary>
public sealed class HistorialIntegralApiTests : IDisposable
{
    private readonly IHistorialBecarioLectura _lectura = Substitute.For<IHistorialBecarioLectura>();
    private readonly IRegistroAccesoConsultaRepository _accesos = Substitute.For<IRegistroAccesoConsultaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly FabricaApiAuditoria _fabrica;

    public HistorialIntegralApiTests()
    {
        _lectura.ObtenerPorPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<HechoHistorialDto>([], 1, 50, 0));
        _lectura.ObtenerEstadosBecasAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _lectura.BuscarBecasAsync(Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<EstadoBecaDto>([], 1, 20, 0));
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _fabrica = new FabricaApiAuditoria(servicios =>
        {
            servicios.Replace(ServiceDescriptor.Scoped(_ => _lectura));
            servicios.Replace(ServiceDescriptor.Scoped(_ => _accesos));
            servicios.Replace(ServiceDescriptor.Scoped(_ => _unitOfWork));
        });
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder401_Cuando_NoHayUsuarioAutenticado()
    {
        using var cliente = _fabrica.CreateClient();

        var respuesta = await cliente.GetAsync(new Uri($"/api/v1/historial/becarios/{Guid.NewGuid()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_ElBecarioIntentaVerElHistorialDeOtraPersona()
    {
        using var cliente = CrearCliente(Guid.NewGuid(), "BECARIO", "historial:leer_propio");

        var respuesta = await cliente.GetAsync(new Uri($"/api/v1/historial/becarios/{Guid.NewGuid()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Debe_DevolverLaFichaYRegistrarAlConsultor_Cuando_ElCoordinadorConsultaUnaPersona()
    {
        var consultor = Guid.NewGuid();
        var persona = Guid.NewGuid();
        using var cliente = CrearCliente(consultor, "COORDINADOR_PROGRAMA", "historial:leer");

        var respuesta = await cliente.GetAsync(new Uri($"/api/v1/historial/becarios/{persona}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("tieneConflictoDobleBeneficio", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await _accesos.Received(1).AgregarAsync(
            Arg.Is<RegistroAccesoConsulta>(r => r.UsuarioAutorId == consultor && r.PostulanteConsultadoId == persona),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_BuscarPorPrograma_Cuando_FinanzasConsultaUnPrograma()
    {
        var programa = Guid.NewGuid();
        using var cliente = CrearCliente(Guid.NewGuid(), "ADMIN_FINANCIERO", "historial:leer");

        var respuesta = await cliente.GetAsync(new Uri($"/api/v1/historial/becarios?programaId={programa}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await _lectura.Received(1).BuscarBecasAsync(programa, null, 1, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder400_Cuando_SeBuscaSinProgramaNiPeriodo()
    {
        using var cliente = CrearCliente(Guid.NewGuid(), "DIRECCION", "historial:leer");

        var respuesta = await cliente.GetAsync(new Uri("/api/v1/historial/becarios", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("CONSULTA_INVALIDA", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private HttpClient CrearCliente(Guid usuario, string roles, string permisos)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, usuario.ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, roles);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        return cliente;
    }
}
