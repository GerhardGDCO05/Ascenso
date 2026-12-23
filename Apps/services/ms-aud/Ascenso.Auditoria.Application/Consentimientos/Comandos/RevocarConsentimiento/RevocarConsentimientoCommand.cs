namespace Ascenso.Auditoria.Application.Consentimientos.Comandos.RevocarConsentimiento;

/// <summary>
/// El becario en sesión retira su consentimiento (HU-33A). Desde ese momento su caso
/// deja de aparecer de forma individual en los reportes.
/// </summary>
public sealed record RevocarConsentimientoCommand(
    Guid ConsentimientoId,
    Guid PostulanteEstudianteId,
    Guid UsuarioId);
