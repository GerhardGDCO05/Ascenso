using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;

public sealed class ObtenerPeriodoAcademicoPorIdQueryHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;

    public ObtenerPeriodoAcademicoPorIdQueryHandler(IPeriodoAcademicoRepository periodoRepository)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        _periodoRepository = periodoRepository;
    }

    public async Task<PeriodoAcademicoDto> EjecutarAsync(
        ObtenerPeriodoAcademicoPorIdQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var periodo = await _periodoRepository.ObtenerPorIdAsync(query.PeriodoAcademicoId, ct)
            ?? throw new PeriodoAcademicoNoEncontradoException(
                $"El periodo académico '{query.PeriodoAcademicoId}' no existe.");

        return PeriodoAcademicoMapeador.ADto(periodo);
    }

    public async Task<PeriodoAcademicoInternoDto> EjecutarInternoAsync(
        ObtenerPeriodoAcademicoPorIdQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var periodo = await _periodoRepository.ObtenerPorIdAsync(query.PeriodoAcademicoId, ct)
            ?? throw new PeriodoAcademicoNoEncontradoException(
                $"El periodo académico '{query.PeriodoAcademicoId}' no existe.");

        return PeriodoAcademicoMapeador.AInternoDto(periodo);
    }
}
