namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Flujo binario de lectura obtenido desde el almacenamiento privado de documentos.
/// </summary>
public sealed record class ResultadoLecturaArchivo(
    Stream Contenido,
    long? TamanioBytes = null);
