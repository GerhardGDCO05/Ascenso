namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;

public sealed record ReabrirSubsanacionDocumentalCommand(
    Guid PostulacionId,
    string Justificacion,
    DateTimeOffset NuevaFechaLimiteCorreccion,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
