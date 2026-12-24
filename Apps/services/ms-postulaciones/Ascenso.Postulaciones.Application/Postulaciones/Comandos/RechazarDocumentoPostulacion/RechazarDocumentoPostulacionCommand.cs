namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;

public sealed record RechazarDocumentoPostulacionCommand(
    Guid PostulacionId,
    Guid DocumentoRequeridoId,
    string MotivoRechazo,
    DateTimeOffset? FechaLimiteCorreccion = null,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
