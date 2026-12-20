using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ListarMisBorradores;

public sealed class ListarMisBorradoresQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;

    public ListarMisBorradoresQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
    }

    public async Task<IReadOnlyList<BorradorPostulacionResumenDto>> HandleAsync(
        ListarMisBorradoresQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository
            .ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);

        if (postulante is null)
        {
            return Array.Empty<BorradorPostulacionResumenDto>();
        }

        var borradores = await _borradorRepository
            .ListarPorPostulanteAsync(postulante.Id, cancellationToken);

        return borradores
            .Select(b => b.AResumenDto())
            .ToArray();
    }
}
