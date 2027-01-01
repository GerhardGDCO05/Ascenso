namespace Ascenso.Plataforma.Application.Comunicaciones.Opciones;

/// <summary>
/// Configuración de URL base y rutas de frontend empleadas al componer enlaces de evaluación del comité.
/// </summary>
public sealed class OpcionesComunicaciones
{
    public const string Seccion = "Comunicaciones";

    public string UrlBaseFrontend { get; set; } = "https://plataforma.ascenso.edu";

    public string RutaRubrica { get; set; } = "/rubricas";

    public string RutaFormularioCalificacion { get; set; } = "/evaluaciones";
}
