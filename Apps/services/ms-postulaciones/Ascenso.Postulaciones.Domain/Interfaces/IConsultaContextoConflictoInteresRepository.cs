namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de lectura segregado para derivar en servidor la convocatoria asociada a una postulación
/// a partir del contexto local de evaluación en MS-POS.
/// </summary>
public interface IConsultaContextoConflictoInteresRepository
{
    Task<Guid?> ObtenerConvocatoriaIdPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);
}
