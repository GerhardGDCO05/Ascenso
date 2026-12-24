namespace Ascenso.Postulaciones.Api.Seguridad;

public static class PoliticasAutorizacionElegibilidad
{
    public const string AnulacionElegibilidad = "AnulacionElegibilidad";
    public const string RolCoordinadorPrograma = PoliticasAutorizacionRubricas.RolCoordinadorPrograma;
    public const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
}

public sealed class OpcionesSeguridadElegibilidad
{
    public const string Seccion = "Seguridad";

    public bool Validar2FaEnAnulacion { get; set; } = true;

    public static OpcionesSeguridadElegibilidad Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesSeguridadElegibilidad();
        configuration.GetSection(Seccion).Bind(opciones);
        return opciones;
    }
}
