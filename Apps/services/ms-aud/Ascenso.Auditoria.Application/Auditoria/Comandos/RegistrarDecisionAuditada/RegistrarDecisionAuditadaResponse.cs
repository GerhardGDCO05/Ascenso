namespace Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;

/// <summary>
/// Resultado del registro. <see cref="EsDuplicado"/> es verdadero cuando el
/// evento ya había sido registrado y no se creó un nuevo eslabón.
/// </summary>
public sealed record RegistrarDecisionAuditadaResponse(
    bool EsDuplicado,
    long? Secuencia,
    string? HashRegistro)
{
    public static RegistrarDecisionAuditadaResponse Duplicado()
        => new(true, null, null);
}
