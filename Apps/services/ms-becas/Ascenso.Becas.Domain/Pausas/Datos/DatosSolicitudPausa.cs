using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Domain.Pausas.Datos;

public sealed record DatosSolicitudPausa(
    string NumeroSolicitud,
    Guid BecaId,
    TipoPausa TipoPausa,
    string Motivo,
    DateOnly FechaInicio,
    DateOnly FechaFinEstimada,
    int DuracionPeriodosSolicitada,
    string UrlDocumentoSoporteFirebase,
    string HashDocumentoSoporteSha256,
    long TamanioDocumentoSoporteBytes,
    string TipoMimeDocumentoSoporte);
