namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Opciones de seguridad y verificación de segundo factor (2FA) para operaciones administrativas de MS-PLT.
/// </summary>
public sealed class OpcionesSeguridadPlataforma
{
    public const string Seccion = "Seguridad";

    public bool Validar2Fa { get; set; } = true;

    public bool ExigirAutenticacionContratosInternos { get; set; } = true;

    public string[] ClientesInternosPermitidos { get; set; } = [];

    public static OpcionesSeguridadPlataforma Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesSeguridadPlataforma();
        configuration.GetSection(Seccion).Bind(opciones);
        return opciones;
    }
}
