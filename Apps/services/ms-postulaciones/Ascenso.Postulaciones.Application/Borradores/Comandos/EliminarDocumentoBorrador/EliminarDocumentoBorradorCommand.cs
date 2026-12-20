namespace Ascenso.Postulaciones.Application.Borradores.Comandos.EliminarDocumentoBorrador;

public sealed record EliminarDocumentoBorradorCommand(
    Guid BorradorId,
    Guid DocumentoRequeridoId);
