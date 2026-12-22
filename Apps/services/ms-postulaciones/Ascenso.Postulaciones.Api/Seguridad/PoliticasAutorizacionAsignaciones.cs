namespace Ascenso.Postulaciones.Api.Seguridad;

public static class PoliticasAutorizacionAsignaciones
{
    public const string GestionAsignacionesEvaluacion = "GestionAsignacionesEvaluacion";
    public const string AutorizacionExcepcionEvaluadorUnico = "AutorizacionExcepcionEvaluadorUnico";
    public const string ConsultaExcepcionEvaluadorUnico = "ConsultaExcepcionEvaluadorUnico";
    public const string ConsultaMisAsignaciones = "ConsultaMisAsignaciones";
    public const string PermisoGestionarComites = "comites:gestionar";
    public const string PermisoCalificarEvaluaciones = "evaluaciones:calificar";
    public const string PermisoAutorizarExcepcion = "asignaciones:autorizar_excepcion";
    public const string RolCoordinadorPrograma = PoliticasAutorizacionRubricas.RolCoordinadorPrograma;
    public const string RolMiembroComite = PoliticasAutorizacionRubricas.RolMiembroComite;
    public const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
}
