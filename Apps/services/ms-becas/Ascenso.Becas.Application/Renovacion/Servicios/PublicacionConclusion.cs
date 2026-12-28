using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;

namespace Ascenso.Becas.Application.Renovacion.Servicios;

internal static class PublicacionConclusion
{
    internal static async Task EncolarAsync(IOutboxBeca outbox, Beca beca,
        ContextoOperacion contexto, CancellationToken token)
    {
        var conclusion = beca.EventosDominio
            .OfType<BecaConcluidaPorVencimientoRenovacionEvento>().Single();
        foreach (var evento in beca.EventosDominio)
            await outbox.EncolarAsync(evento, beca.Version, token);
        await outbox.EncolarMensajeAsync(FabricaEventosAuditoria.CrearHechoReportable(
            "BECA_FINALIZADA", conclusion.ProgramaBecaId, conclusion.PeriodoOrigenId,
            beca.Id, beca.PostulanteEstudianteId, contexto, beca.Version, conclusion.EventId), token);
    }
}
