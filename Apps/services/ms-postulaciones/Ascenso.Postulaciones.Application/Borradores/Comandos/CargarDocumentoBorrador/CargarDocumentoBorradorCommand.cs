namespace Ascenso.Postulaciones.Application.Borradores.Comandos.CargarDocumentoBorrador;

public sealed record CargarDocumentoBorradorCommand(
    Guid BorradorId,
    Guid DocumentoRequeridoId,
    string NombreArchivoOriginal,
    string TipoMime,
    Stream Contenido);
