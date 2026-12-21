namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Permisos PBAC de la exportación para auditorías externas (RF-36).
/// </summary>
public static class PermisosAuditoriaExterna
{
    /// <summary>
    /// HU-36A/HU-36B: definir parámetros y generar paquetes para entes reguladores o
    /// auditores externos (asignado por defecto a <c>ADMIN_FINANCIERO</c>, <c>DIRECCION</c>
    /// y <c>AUDITOR_EXTERNO</c>). Exige además segundo factor.
    /// </summary>
    public const string Exportar = "auditoria:exportar_externa";
}
