using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Programas;

/// <summary>
/// Implementación local utilizada cuando la validación remota contra <c>MS-PRG</c> está deshabilitada.
/// </summary>
internal sealed class ValidadorProgramasSinOperacion : IValidadorProgramasClient
{
    public Task ValidarExistenciaProgramasAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(programaIds);

        if (programaIds.Any(id => id == Guid.Empty))
        {
            throw new ProgramaNoEncontradoException([Guid.Empty]);
        }

        return Task.CompletedTask;
    }
}
