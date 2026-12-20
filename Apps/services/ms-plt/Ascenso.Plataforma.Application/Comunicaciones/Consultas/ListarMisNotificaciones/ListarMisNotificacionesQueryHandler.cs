using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Consultas.ListarMisNotificaciones;

/// <summary>
/// Lista de forma paginada las notificaciones pertenecientes al usuario autenticado.
/// </summary>
public sealed class ListarMisNotificacionesQueryHandler
{
    public const int TamanoPaginaMaximo = 50;

    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUsuarioActual _usuarioActual;

    public ListarMisNotificacionesQueryHandler(
        INotificacionRepository notificacionRepository,
        IUsuarioActual usuarioActual)
    {
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);

        _notificacionRepository = notificacionRepository;
        _usuarioActual = usuarioActual;
    }

    public async Task<ListaPaginadaDto<NotificacionDto>> EjecutarAsync(
        ListarMisNotificacionesQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        var pagina = Math.Max(1, query.Pagina);
        var tamanoPagina = Math.Clamp(query.TamanoPagina, 1, TamanoPaginaMaximo);

        var (elementos, totalRegistros) = await _notificacionRepository.ListarPorUsuarioAsync(
            usuarioId,
            query.SoloNoLeidas,
            pagina,
            tamanoPagina,
            ct);

        var totalPaginas = totalRegistros == 0
            ? 0
            : (int)Math.Ceiling(totalRegistros / (double)tamanoPagina);

        var dtos = elementos.Select(ComunicacionesMapeador.Mapear).ToArray();

        return new ListaPaginadaDto<NotificacionDto>(
            dtos,
            pagina,
            tamanoPagina,
            totalRegistros,
            totalPaginas);
    }
}
