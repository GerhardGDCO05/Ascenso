using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarMisPostulaciones;

public sealed class ListarMisPostulacionesQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;

    public ListarMisPostulacionesQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
    }

    public async Task<IReadOnlyList<PostulacionResumenDto>> HandleAsync(
        ListarMisPostulacionesQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);
        if (postulante is null)
        {
            return Array.Empty<PostulacionResumenDto>();
        }

        var postulaciones = await _postulacionRepository.ListarPorPostulanteAsync(
            postulante.Id,
            cancellationToken);

        return postulaciones
            .OrderByDescending(p => p.FechaEnvio)
            .Select(p => p.AResumenDto())
            .ToArray();
    }
}
