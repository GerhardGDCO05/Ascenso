using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Domain.Transiciones;

/// <summary>Transiciones de EstadoPausa definidas en la Tabla 3.3 del DDD.</summary>
public static class TransicionesPausa
{
    public static TablaTransiciones<EstadoPausa> Tabla { get; } = new(
        [
            (EstadoPausa.Solicitada, EstadoPausa.EnRevision),
            (EstadoPausa.EnRevision, EstadoPausa.AprobadaActiva),
            (EstadoPausa.EnRevision, EstadoPausa.Rechazada),
            (EstadoPausa.AprobadaActiva, EstadoPausa.Reactivada)
        ],
        [EstadoPausa.Rechazada, EstadoPausa.Reactivada]);
}
