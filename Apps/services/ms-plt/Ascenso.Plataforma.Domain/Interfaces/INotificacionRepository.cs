using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="Notificacion"/>.
/// </summary>
public interface INotificacionRepository
{
    Task AgregarAsync(Notificacion notificacion, CancellationToken ct = default);

    Task<Notificacion?> ObtenerPorIdAsync(Guid notificacionId, CancellationToken ct = default);

    Task<(IReadOnlyList<Notificacion> Elementos, int TotalRegistros)> ListarPorUsuarioAsync(
        Guid usuarioDestinatarioId,
        bool soloNoLeidas,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);
}
