namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;

public sealed record AprobarDocumentoPostulacionCommand(
    Guid PostulacionId,
    Guid DocumentoRequeridoId,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
