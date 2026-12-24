namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Opciones de endurecimiento de seguridad para operaciones sobre convocatorias.
/// </summary>
public sealed class OpcionesSeguridadConvocatorias
{
    public const string Seccion = "Seguridad";

    public bool Validar2FaEnMutaciones { get; set; } = true;

    public static OpcionesSeguridadConvocatorias Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesSeguridadConvocatorias();
        configuration.GetSection(Seccion).Bind(opciones);
        return opciones;
    }
}
