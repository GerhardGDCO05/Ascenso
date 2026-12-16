namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto saliente hacia <c>MS-PRG</c> para verificar la existencia real de los programas
/// asignados en el alcance de un usuario interno.
/// </summary>
public interface IValidadorProgramasClient
{
    Task ValidarExistenciaProgramasAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default);
}
