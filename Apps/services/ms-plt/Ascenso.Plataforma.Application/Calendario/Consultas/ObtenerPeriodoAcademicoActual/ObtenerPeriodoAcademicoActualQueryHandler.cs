using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;

public sealed class ObtenerPeriodoAcademicoActualQueryHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;

    public ObtenerPeriodoAcademicoActualQueryHandler(IPeriodoAcademicoRepository periodoRepository)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        _periodoRepository = periodoRepository;
    }

    public async Task<PeriodoAcademicoDto> EjecutarAsync(CancellationToken ct = default)
    {
        var periodo = await _periodoRepository.ObtenerActualAsync(ct)
            ?? throw new PeriodoAcademicoNoEncontradoException(
                "No existe ningún periodo académico vigente configurado en el sistema.");

        return PeriodoAcademicoMapeador.ADto(periodo);
    }

    public async Task<PeriodoAcademicoInternoDto> EjecutarInternoAsync(CancellationToken ct = default)
    {
        var periodo = await _periodoRepository.ObtenerActualAsync(ct)
            ?? throw new PeriodoAcademicoNoEncontradoException(
                "No existe ningún periodo académico vigente configurado en el sistema.");

        return PeriodoAcademicoMapeador.AInternoDto(periodo);
    }
}
