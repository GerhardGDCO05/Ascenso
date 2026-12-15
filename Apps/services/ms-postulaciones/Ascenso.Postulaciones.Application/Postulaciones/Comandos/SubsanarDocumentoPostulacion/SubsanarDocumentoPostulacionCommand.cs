namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;

public sealed record SubsanarDocumentoPostulacionCommand(
    Guid PostulacionId,
    Guid DocumentoRequeridoId,
    string NombreArchivoOriginal,
    string TipoMime,
    Stream Contenido);
