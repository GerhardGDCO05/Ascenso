namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Políticas de acceso al historial del becario (RF-28).
/// </summary>
public static class PoliticasHistorial
{
    /// <summary>Claim de Keycloak con el postulante asociado al usuario en sesión.</summary>
    public const string ClaimPostulante = "postulante_id";

    public const string RolBecario = "BECARIO";

    /// <summary>HU-28A: el becario en sesión consulta solo su propio historial.</summary>
    public const string Propio = "historial:propio";
}
