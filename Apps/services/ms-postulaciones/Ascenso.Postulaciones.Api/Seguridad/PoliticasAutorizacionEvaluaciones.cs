namespace Ascenso.Postulaciones.Api.Seguridad;

public static class PoliticasAutorizacionEvaluaciones
{
    public const string GestionMisEvaluaciones = "GestionMisEvaluaciones";
    public const string SupervisionEvaluaciones = "SupervisionEvaluaciones";
    public const string PermisoCalificarEvaluaciones = "evaluaciones:calificar";
    public const string PermisoGestionarComites = "comites:gestionar";
    public const string RolCoordinadorPrograma = PoliticasAutorizacionRubricas.RolCoordinadorPrograma;
    public const string RolMiembroComite = PoliticasAutorizacionRubricas.RolMiembroComite;
}
