namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Políticas PBAC del historial del becario (RF-28). Se validan permisos
/// <c>recurso:accion</c>, no nombres de roles, según el estándar de permisos del equipo.
/// </summary>
public static class PoliticasHistorial
{
    /// <summary>Claim de Keycloak con el postulante asociado al usuario en sesión.</summary>
    public const string ClaimPostulante = "postulante_id";

    /// <summary>HU-28A: consultar el historial propio (asignado por defecto a <c>BECARIO</c>).</summary>
    public const string LeerPropio = "historial:leer_propio";

    /// <summary>
    /// HU-28B: consultar el historial de cualquier persona (asignado por defecto a
    /// <c>COORDINADOR_PROGRAMA</c>, <c>ADMIN_FINANCIERO</c> y <c>DIRECCION</c>).
    /// </summary>
    public const string Leer = "historial:leer";

    /// <summary>Claim con el identificador del usuario en Keycloak.</summary>
    public const string ClaimUsuario = "sub";

    public const string ClaimRoles = "roles";
}
