using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de almacenamiento privado para documentos de soporte en borradores de postulación.
/// </summary>
public interface IAlmacenamientoArchivosBorrador
{
    Task<ResultadoArchivoAlmacenado> SubirAsync(
        Stream contenido,
        string tipoMime,
        string rutaLogica,
        CancellationToken cancellationToken = default);

    Task<UrlPrevisualizacionDocumento> GenerarUrlFirmadaLecturaAsync(
        string rutaAlmacenamiento,
        TimeSpan vigencia,
        CancellationToken cancellationToken = default);

    Task<ResultadoLecturaArchivo?> AbrirLecturaAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default);
}
