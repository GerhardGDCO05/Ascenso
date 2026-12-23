namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Se lanza cuando una decisión no trae los datos obligatorios de HU-35A
/// (usuario resolutor, rol, justificación, entidad afectada o evento de origen).
/// </summary>
public sealed class DecisionAuditadaInvalidaException : DomainException
{
    public const string CodigoError = "DECISION_AUDITADA_INVALIDA";

    public DecisionAuditadaInvalidaException(string campo, string motivo)
        : base(CodigoError, 400, $"La decisión auditada es inválida: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}
