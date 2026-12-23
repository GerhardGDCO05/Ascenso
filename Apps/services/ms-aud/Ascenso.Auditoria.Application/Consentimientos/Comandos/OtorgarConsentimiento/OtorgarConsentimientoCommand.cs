namespace Ascenso.Auditoria.Application.Consentimientos.Comandos.OtorgarConsentimiento;

/// <summary>
/// El becario en sesión autoriza que su caso aparezca de forma individual en el
/// reporte de impacto de un donante (HU-33A). El postulante sale del token, no del cuerpo.
/// </summary>
public sealed record OtorgarConsentimientoCommand(
    Guid PostulanteEstudianteId,
    Guid UsuarioId,
    Guid BecaId,
    Guid DonanteId,
    string? AlcanceConsentimiento);
