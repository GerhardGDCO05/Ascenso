namespace Ascenso.Auditoria.Infrastructure.Mensajeria;

/// <summary>
/// Nombres de intercambios y colas de RabbitMQ usados por MS-AUD.
/// </summary>
public static class NombresMensajeria
{
    public const string IntercambioDecisionAuditable = "Ascenso.Auditoria:DecisionAuditable";

    public const string ColaRegistroAuditoria = "ms-aud.registro-auditoria";
}
