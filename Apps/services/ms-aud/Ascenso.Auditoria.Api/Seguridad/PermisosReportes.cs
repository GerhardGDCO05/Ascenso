namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Permisos PBAC de la reportería de MS-AUD.
/// </summary>
public static class PermisosReportes
{
    /// <summary>HU-34A: panel consolidado institucional (asignado por defecto solo a <c>DIRECCION</c>).</summary>
    public const string LeerInstitucional = "reportes:leer_institucional";
}
