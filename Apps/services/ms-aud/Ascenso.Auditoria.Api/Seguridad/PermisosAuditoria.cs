namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Permisos PBAC de MS-AUD (claim <c>permissions</c>, catálogo de <c>docs/est_ndar_de_permisos_y_realm.md</c>).
/// </summary>
public static class PermisosAuditoria
{
    public const string ClaimPermisos = "permissions";

    /// <summary>Consulta de la bitácora de decisiones: Dirección y Auditoría Interna (HU-35B).</summary>
    public const string Leer = "auditoria:leer";
}
