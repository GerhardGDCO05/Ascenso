using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Consentimientos.Consultas;

/// <summary>
/// Consentimientos del becario en sesión, vigentes y revocados (HU-33A).
/// </summary>
public sealed record ObtenerMisConsentimientosQuery(Guid PostulanteEstudianteId);

/// <summary>
/// Lista los consentimientos del becario, del más reciente al más antiguo.
/// </summary>
public sealed class ObtenerMisConsentimientosQueryHandler
{
    private readonly IConsentimientoDatosBecarioRepository _repositorio;

    public ObtenerMisConsentimientosQueryHandler(IConsentimientoDatosBecarioRepository repositorio)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
    }

    public async Task<IReadOnlyList<ConsentimientoDto>> HandleAsync(
        ObtenerMisConsentimientosQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var consentimientos = await _repositorio.ListarPorPostulanteAsync(query.PostulanteEstudianteId, cancellationToken);

        return consentimientos
            .OrderByDescending(c => c.FechaConsentimiento)
            .Select(c => new ConsentimientoDto(
                c.Id, c.BecaId, c.DonanteId, c.AlcanceConsentimiento, c.FechaConsentimiento, c.EstaVigente, c.FechaRevocacion))
            .ToList();
    }
}
