namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Permisos PBAC de la reportería de MS-AUD.
/// </summary>
public static class PermisosReportes
{
    public const string Financiero = "ReporteFinancieroPrograma";

    /// <summary>HU-34A: panel consolidado institucional (asignado por defecto solo a <c>DIRECCION</c>).</summary>
    public const string LeerInstitucional = "reportes:leer_institucional";

    /// <summary>
    /// HU-33A: reporte de impacto de un donante (asignado por defecto a
    /// <c>COORDINADOR_PROGRAMA</c>, <c>ADMIN_FINANCIERO</c> y <c>DIRECCION</c>; DEC-06).
    /// </summary>
    public const string LeerImpactoDonante = "reportes:leer_impacto_donante";

    /// <summary>
    /// HU-33B: exportar el reporte de impacto a PDF o Excel con sello institucional
    /// (asignado por defecto a <c>COORDINADOR_PROGRAMA</c> y <c>DIRECCION</c>).
    /// </summary>
    public const string ExportarImpactoDonante = "reportes:exportar_impacto_donante";

    /// <summary>
    /// HU-33A: el becario otorga, consulta y revoca su consentimiento de datos
    /// individuales (asignado por defecto a <c>BECARIO</c>).
    /// </summary>
    public const string GestionarConsentimientoPropio = "consentimiento:gestionar_propio";
}
