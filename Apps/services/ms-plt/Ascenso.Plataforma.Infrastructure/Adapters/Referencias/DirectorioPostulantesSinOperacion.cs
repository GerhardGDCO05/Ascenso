using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Referencias;

/// <summary>
/// Implementación local cuando la integración con <c>MS-POS</c> está deshabilitada.
/// </summary>
internal sealed class DirectorioPostulantesSinOperacion : IDirectorioPostulantesClient
{
    public Task<Guid?> ObtenerUsuarioIdAsync(Guid postulanteId, CancellationToken ct = default) =>
        Task.FromResult<Guid?>(null);
}
