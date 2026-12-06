namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Resultado de almacenar un documento de soporte en Firebase Storage o almacenamiento local.
/// </summary>
public sealed record class ResultadoArchivoAlmacenado(
    string RutaAlmacenamiento,
    string HashSha256,
    long TamanioBytes);

/// <summary>
/// URL firmada temporal para previsualización privada de un documento cargado.
/// </summary>
public sealed record class UrlPrevisualizacionDocumento(
    string Url,
    DateTimeOffset ExpiraEn);
