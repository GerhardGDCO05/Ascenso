namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Opciones de seguridad y verificación de segundo factor (2FA) para operaciones administrativas de MS-PLT.
/// </summary>
public sealed class OpcionesSeguridadPlataforma
{
    public const string Seccion = "Seguridad";
    public const string RolMarca2FaPorDefecto = "EXIGE_2FA";

    public bool Validar2Fa { get; set; } = true;

    public bool ExigirAutenticacionContratosInternos { get; set; } = true;

    public string[] ClientesInternosPermitidos { get; set; } = [];

    public string RolMarca2Fa { get; set; } = RolMarca2FaPorDefecto;

    public static OpcionesSeguridadPlataforma Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesSeguridadPlataforma();
        configuration.GetSection(Seccion).Bind(opciones);

        var rolMarcaKeycloak = configuration["KeycloakAdmin:RolMarca2Fa"];
        if (string.IsNullOrWhiteSpace(configuration[$"{Seccion}:RolMarca2Fa"])
            && !string.IsNullOrWhiteSpace(rolMarcaKeycloak))
        {
            opciones.RolMarca2Fa = rolMarcaKeycloak.Trim();
        }
        else if (string.IsNullOrWhiteSpace(opciones.RolMarca2Fa))
        {
            opciones.RolMarca2Fa = RolMarca2FaPorDefecto;
        }
        else
        {
            opciones.RolMarca2Fa = opciones.RolMarca2Fa.Trim();
        }

        return opciones;
    }
}
