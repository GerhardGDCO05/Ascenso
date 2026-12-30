using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Renovacion.Servicios;

internal static class ReservaVigente
{
    public static async Task<Guid> ObtenerIdAsync(Beca beca,
        ISolicitudRenovacionRepository solicitudes, CancellationToken token)
    {
        var reservaId = beca.BecaAnteriorId is Guid anterior
            ? await solicitudes.ObtenerReservaAprobadaAsync(anterior, beca.PeriodoVigenteActualId, token)
            : beca.Oferta?.ReservaPresupuestoId;
        if (reservaId is not Guid id || id == Guid.Empty)
            throw new ConflictoOperacionException("No se identificó la reserva activa de la beca.");
        return id;
    }
}
