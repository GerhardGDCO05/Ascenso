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
}
