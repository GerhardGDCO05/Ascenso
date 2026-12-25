using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.IntegrationTests.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Auditoria.IntegrationTests.RF40_IndicadoresDireccion;

/// <summary>
/// Adaptador de pruebas HTTP/SignalR para RF-40 sobre <see cref="FabricaApiAuditoria"/>
/// conectado a PostgreSQL real (Testcontainers), sin paquetes NuGet adicionales.
/// </summary>
internal sealed class IndicadoresDireccionTestApi : IDisposable
{
    public const string RutaIndicadores = "/api/v1/indicadores/direccion";
    public const string RutaNegotiate = "/hubs/indicadores-direccion/negotiate?negotiateVersion=1";
    public const string OrigenPermitido = "http://localhost:3000";

    private readonly FabricaApiAuditoria _fabrica;

    public IndicadoresDireccionTestApi(
        string cadenaConexion,
        INotificadorIndicadoresDireccion? notificador = null,
        string? origenPermitido = OrigenPermitido)
    {
        var ajustes = new Dictionary<string, string>
        {
            ["ConnectionStrings:Auditoria"] = cadenaConexion,
        };
        if (!string.IsNullOrWhiteSpace(origenPermitido))
        {
            ajustes["Cors:AllowedOrigins:0"] = origenPermitido;
        }

        _fabrica = new FabricaApiAuditoria(
            servicios =>
            {
                servicios.Replace(ServiceDescriptor.Singleton<TimeProvider>(
                    new RelojFijoIntegracion(IndicadoresDireccionIntegrationMother.FechaBase)));
                if (notificador is not null)
                {
                    servicios.Replace(ServiceDescriptor.Singleton(notificador));
                }
            },
            ajustes);
    }

    public HttpClient CrearClienteAnonimo()
        => _fabrica.CreateClient();

    public HttpClient CrearClienteDireccionCon2FA()
        => CrearCliente("DIRECCION", PermisosReportes.LeerInstitucional, "[\"pwd\",\"totp\"]");

    public HttpClient CrearClienteDireccionSin2FA()
        => CrearCliente("DIRECCION", PermisosReportes.LeerInstitucional, "[\"pwd\"]");

    public HttpClient CrearClienteSinPermisoCon2FA()
        => CrearCliente("COORDINADOR_PROGRAMA", PoliticasHistorial.Leer, "[\"pwd\",\"totp\"]");

    public async Task ProyectarAsync(params ProyectarEventoIndicadorDireccionCommand[] comandos)
    {
        await using var alcance = _fabrica.Services.CreateAsyncScope();
        var handler = alcance.ServiceProvider.GetRequiredService<ProyectarEventoIndicadorDireccionCommandHandler>();
        foreach (var comando in comandos)
        {
            await handler.HandleAsync(comando, CancellationToken.None);
        }
    }

    public void Dispose() => _fabrica.Dispose();

    private HttpClient CrearCliente(string roles, string permisos, string? amr)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, roles);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        if (!string.IsNullOrWhiteSpace(amr))
        {
            cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraAmr, amr);
        }

        return cliente;
    }
}
