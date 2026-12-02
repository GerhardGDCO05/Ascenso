namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Documento de soporte exigido por una convocatoria en MS-PRG.
/// </summary>
public sealed record class DocumentoRequeridoConvocatoria(
    Guid Id,
    string TipoDocumento,
    string Nombre,
    string? Descripcion,
    bool Obligatorio,
    IReadOnlyList<string> TiposMimePermitidos,
    int TamanioMaximoMb);
