using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de solo lectura para consultar las becas activas de un postulante en MS-BEC.
/// </summary>
public interface IBecasActivasClient
{
    /// <summary>
    /// Consulta las becas activas del postulante para validar la regla de no doble beneficio (DEC-05).
    /// Lanza <see cref="Excepciones.DependenciaNoDisponibleException"/> ante fallos de comunicación o contrato.
    /// </summary>
    Task<IReadOnlyList<BecaActivaInformacion>> ConsultarActivasAsync(
        Guid postulanteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);
}
