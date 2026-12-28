namespace Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

/// <summary>Verifica en MS-PRG el convenio y la asignación institucional del enlace.</summary>
public interface IVinculoProgramaUniversidad
{
    Task<bool> VerificarAsync(Guid programaId, Guid universidadId, Guid usuarioId,
        CancellationToken cancellationToken = default);
}
