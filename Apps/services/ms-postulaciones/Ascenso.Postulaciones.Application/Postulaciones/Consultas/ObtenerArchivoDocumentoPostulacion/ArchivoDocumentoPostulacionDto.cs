namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;

public sealed record ArchivoDocumentoPostulacionDto(
    Stream Contenido,
    string TipoMime,
    string NombreArchivo,
    long? TamanioBytes);
