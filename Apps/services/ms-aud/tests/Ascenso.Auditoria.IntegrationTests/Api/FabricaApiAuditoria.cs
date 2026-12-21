using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Auditoria.IntegrationTests.Api;

/// <summary>
/// Levanta la API en memoria sin RabbitMQ, con autenticación por cabeceras y con
/// la posibilidad de reemplazar servicios por dobles de prueba.
/// </summary>
public sealed class FabricaApiAuditoria : WebApplicationFactory<Program>
{
    private readonly Action<IServiceCollection> _configurarServicios;

    public FabricaApiAuditoria(Action<IServiceCollection> configurarServicios)
    {
        _configurarServicios = configurarServicios;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting("Mensajeria:Habilitada", "false");
        builder.UseSetting("Keycloak:Authority", string.Empty);
        builder.UseSetting("Reporteria:ActualizacionHabilitada", "false");
        builder.ConfigureTestServices(servicios =>
        {
            servicios.AddAuthentication(AutenticacionDePrueba.Esquema)
                .AddScheme<AuthenticationSchemeOptions, AutenticacionDePrueba>(AutenticacionDePrueba.Esquema, _ => { });
            servicios.PostConfigure<AuthenticationOptions>(opciones =>
            {
                opciones.DefaultScheme = AutenticacionDePrueba.Esquema;
                opciones.DefaultAuthenticateScheme = AutenticacionDePrueba.Esquema;
                opciones.DefaultChallengeScheme = AutenticacionDePrueba.Esquema;
            });
            _configurarServicios(servicios);
        });
    }
}
