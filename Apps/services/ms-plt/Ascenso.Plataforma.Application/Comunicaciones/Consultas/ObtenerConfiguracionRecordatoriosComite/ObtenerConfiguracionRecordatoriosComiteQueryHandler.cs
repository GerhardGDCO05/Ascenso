using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;

/// <summary>
/// Devuelve la configuración efectiva de recordatorios del comité para un programa
/// (persistida o valor por defecto <c>[5, 2]</c>).
/// </summary>
public sealed class ObtenerConfiguracionRecordatoriosComiteQueryHandler
{
    private readonly IConfiguracionRecordatorioRepository _configuracionRepository;

    public ObtenerConfiguracionRecordatoriosComiteQueryHandler(
        IConfiguracionRecordatorioRepository configuracionRepository)
    {
        ArgumentNullException.ThrowIfNull(configuracionRepository);
        _configuracionRepository = configuracionRepository;
    }

    public async Task<ConfiguracionRecordatorioDto> EjecutarAsync(
        ObtenerConfiguracionRecordatoriosComiteQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var configuracion = await _configuracionRepository.ObtenerSoloLecturaPorProgramaYTipoAsync(
            query.ProgramaBecaId,
            TipoPlazoVencimiento.EvaluacionComite,
            ct);

        return configuracion is null
            ? ComunicacionesMapeador.MapearPorDefecto(query.ProgramaBecaId, TipoPlazoVencimiento.EvaluacionComite)
            : ComunicacionesMapeador.Mapear(configuracion);
    }
}
