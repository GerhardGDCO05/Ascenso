using Microsoft.Extensions.Configuration;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Configuración del cliente administrativo de Keycloak para sincronización de roles, permisos y sesiones.
/// </summary>
public sealed class OpcionesKeycloakAdmin
{
    public const string Seccion = "KeycloakAdmin";

    public bool Habilitado { get; set; }

    public string UrlBase { get; set; } = "http://localhost:8080";

    public string Realm { get; set; } = "ascenso";

    public string ClientId { get; set; } = "ascenso-plt-admin";

    public string ClientSecret { get; set; } = string.Empty;

    public string ClientePermisos { get; set; } = "ascenso-permissions";

    public string RolMarca2Fa { get; set; } = "EXIGE_2FA";

    public int TimeoutSegundos { get; set; } = 5;

    public static OpcionesKeycloakAdmin Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesKeycloakAdmin();
        configuration.GetSection(Seccion).Bind(opciones);

        if (opciones.TimeoutSegundos <= 0)
        {
            opciones.TimeoutSegundos = 5;
        }

        return opciones;
    }
}
