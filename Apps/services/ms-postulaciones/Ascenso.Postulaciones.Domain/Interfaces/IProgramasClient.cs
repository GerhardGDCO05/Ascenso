using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de solo lectura para consultar la política de cobertura y acumulación
/// de un programa de becas en MS-PRG.
/// </summary>
public interface IProgramasClient
{
    /// <summary>
    /// Obtiene la modalidad de cobertura y regla de acumulación del programa en MS-PRG.
    /// Retorna <c>null</c> ante <c>404 Not Found</c> y lanza
    /// <see cref="Excepciones.DependenciaNoDisponibleException"/> ante fallos de comunicación o contrato.
    /// </summary>
    Task<ProgramaBecaPolitica?> ObtenerPoliticaPorIdAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default);
}
