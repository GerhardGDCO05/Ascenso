using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;

/// <summary>
/// Lee de la proyección de reportería los movimientos de fondos y las becas que caen en el
/// alcance de una plantilla, hasta la fecha de corte (HU-36B).
/// </summary>
public interface IPaqueteAuditoriaLectura
{
    Task<DatosPaqueteAuditoria> ObtenerDatosAsync(
        PlantillaExportacionAuditoria plantilla,
        DateTimeOffset fechaCorte,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Identificación impresa en el paquete: código de verificación y fecha de generación.
/// </summary>
public sealed record SelloPaquete(Guid CodigoVerificacion, DateTimeOffset FechaGeneracion);

/// <summary>
/// ZIP generado y las sumas que el generador obtuvo al volver a leer sus propios archivos.
/// </summary>
public sealed record PaqueteGenerado(byte[] Zip, SumasArchivosPaquete Sumas);

/// <summary>
/// Arma el ZIP con los CSV, el resumen en el formato preferido y el manifiesto (HU-36B).
/// </summary>
public interface IGeneradorPaqueteAuditoria
{
    PaqueteGenerado Generar(
        PlantillaExportacionAuditoria plantilla,
        DatosPaqueteAuditoria datos,
        ResumenPaqueteAuditoria resumen,
        SelloPaquete sello);
}
