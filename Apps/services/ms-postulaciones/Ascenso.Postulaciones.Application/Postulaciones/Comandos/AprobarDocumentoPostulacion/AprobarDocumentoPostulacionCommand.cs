namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;

public sealed record AprobarDocumentoPostulacionCommand(
    Guid PostulacionId,
    Guid DocumentoRequeridoId);
