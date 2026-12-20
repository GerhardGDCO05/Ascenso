namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerPrevisualizacionDocumento;

public sealed record ObtenerPrevisualizacionDocumentoQuery(
    Guid BorradorId,
    Guid DocumentoRequeridoId);
