namespace Ascenso.Postulaciones.Api.Seguridad;

public static class PoliticasAutorizacionConflictosInteres
{
    public const string RegistroConflictoInteres = "RegistroConflictoInteres";
    public const string ConsultaConflictosInteresPostulacion = "ConsultaConflictosInteresPostulacion";
    public const string ListadoAlertasConflictosInteres = "ListadoAlertasConflictosInteres";
    public const string GestionDelegacionConflictoInteres = "GestionDelegacionConflictoInteres";
    public const string PermisoCalificarEvaluaciones = "evaluaciones:calificar";
    public const string PermisoGestionarComites = "comites:gestionar";
    public const string PermisoGestionarConflictosInteres = "conflictos_interes:gestionar";
    public const string RolMiembroComite = PoliticasAutorizacionConsolidacion.RolMiembroComite;
    public const string RolCoordinadorPrograma = PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma;
    public const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
}
