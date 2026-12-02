using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de solo lectura para consultar convocatorias desde MS-PRG.
/// </summary>
public interface IConvocatoriasClient
{
    /// <summary>
    /// Consulta las convocatorias actualmente abiertas en MS-PRG.
    /// Lanza <see cref="Excepciones.DependenciaNoDisponibleException"/> ante fallos de comunicación o contrato.
    /// </summary>
    Task<IReadOnlyList<ConvocatoriaAbiertaInformacion>> ConsultarAbiertasAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consulta el detalle de una convocatoria por identificador en MS-PRG.
    /// Retorna <c>null</c> cuando MS-PRG responde <c>404 Not Found</c> y lanza
    /// <see cref="Excepciones.DependenciaNoDisponibleException"/> ante fallos de comunicación o contrato.
    /// </summary>
    Task<ConvocatoriaInformacion?> ObtenerPorIdAsync(
        Guid convocatoriaId,
        CancellationToken cancellationToken = default);
}
