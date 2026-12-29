using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;

public sealed class ConsultaUsoPeriodo(BecasDbContext db) : IConsultaUsoPeriodo
{
    public Task<bool> EstaEnUsoAsync(Guid periodoId, CancellationToken ct)
        => db.Becas.Where(b => b.PeriodoOtorgamientoId == periodoId || b.PeriodoVigenteActualId == periodoId)
            .Select(b => b.Id)
            .Concat(db.SolicitudesRenovacion.Where(s => s.PeriodoOrigenId == periodoId || s.PeriodoSolicitadoId == periodoId)
                .Select(s => s.Id))
            .Concat(db.CalendariosDesembolso.Where(c => c.PeriodoAcademicoId == periodoId).Select(c => c.Id))
            .Concat(db.ReportesAcademicos.Where(r => r.PeriodoAcademicoId == periodoId).Select(r => r.Id))
            .AnyAsync(ct);
}
