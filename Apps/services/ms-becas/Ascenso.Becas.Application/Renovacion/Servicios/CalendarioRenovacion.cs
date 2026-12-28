using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Puertos;

namespace Ascenso.Becas.Application.Renovacion.Servicios;

internal static class CalendarioRenovacion
{
    internal static async Task<VentanaRenovacionPrograma> ObtenerVentanaAsync(
        IPeriodoSiguienteRenovacionPrograma periodos, IVentanaRenovacionPrograma ventanas,
        Guid programaId, Guid origenId, Guid destinoId, CancellationToken token,
        bool esVencimiento = false)
    {
        var siguiente = await periodos.ObtenerAsync(programaId, origenId, token);
        if (siguiente is null || siguiente.ProgramaBecaId != programaId
            || siguiente.PeriodoOrigenId != origenId || siguiente.PeriodoSiguienteId == Guid.Empty
            || siguiente.PeriodoSiguienteId == origenId)
            throw new ConfiguracionProgramaNoDisponibleException(programaId,
                "MS-PRG no confirmó el periodo siguiente de la beca.");
        if (esVencimiento && siguiente.PeriodoSiguienteId != destinoId)
            throw new ConfiguracionProgramaNoDisponibleException(programaId,
                "El periodo siguiente cambió antes de concluir la beca.");
        if (siguiente.PeriodoSiguienteId != destinoId)
            throw new ConflictoOperacionException(
                "Solo se puede renovar para el periodo inmediatamente siguiente.");

        var ventana = await ventanas.ObtenerAsync(programaId, destinoId, token);
        if (ventana is null || !ventana.Activo || ventana.Inicio == default
            || ventana.Fin < ventana.Inicio || ventana != siguiente.Ventana)
            throw new ConfiguracionProgramaNoDisponibleException(programaId,
                "Las fuentes de MS-PRG no confirman la misma ventana de renovación activa.");
        return ventana;
    }
}
