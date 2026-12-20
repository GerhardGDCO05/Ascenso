using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Consultas.ListarPeriodosAcademicos;

public sealed class ListarPeriodosAcademicosQueryHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;

    public ListarPeriodosAcademicosQueryHandler(IPeriodoAcademicoRepository periodoRepository)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        _periodoRepository = periodoRepository;
    }

    public async Task<IReadOnlyList<PeriodoAcademicoDto>> EjecutarAsync(
        ListarPeriodosAcademicosQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        EstadoPeriodo? filtroEstado = null;
        if (!string.IsNullOrWhiteSpace(query.Estado))
        {
            filtroEstado = EstadoPeriodoExtensions.DesdeCodigo(query.Estado);
        }

        var periodos = await _periodoRepository.ListarAsync(filtroEstado, ct);

        return periodos
            .OrderBy(p => p.OrdenSecuencia)
            .Select(PeriodoAcademicoMapeador.ADto)
            .ToArray();
    }
}
