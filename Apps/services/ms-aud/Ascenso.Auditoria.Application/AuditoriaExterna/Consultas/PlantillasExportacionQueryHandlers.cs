using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;

/// <summary>
/// Lista las plantillas de exportación, por defecto solo las activas (HU-36A).
/// </summary>
public sealed record ListarPlantillasExportacionQuery(bool SoloActivas = true);

/// <summary>
/// Obtiene una plantilla de exportación por su identificador (HU-36A).
/// </summary>
public sealed record ObtenerPlantillaExportacionQuery(Guid PlantillaId);

/// <summary>
/// Consultas de las plantillas de exportación para auditoría externa.
/// </summary>
public sealed class PlantillasExportacionQueryHandler
{
    private readonly IPlantillaExportacionRepository _repositorio;

    public PlantillasExportacionQueryHandler(IPlantillaExportacionRepository repositorio)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
    }

    public async Task<IReadOnlyList<PlantillaExportacionDto>> HandleAsync(
        ListarPlantillasExportacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var plantillas = await _repositorio.ListarAsync(query.SoloActivas, cancellationToken);
        return plantillas
            .OrderBy(p => p.NombrePlantilla, StringComparer.CurrentCultureIgnoreCase)
            .Select(PlantillaExportacionDto.Desde)
            .ToList();
    }

    public async Task<PlantillaExportacionDto> HandleAsync(
        ObtenerPlantillaExportacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var plantilla = await _repositorio.ObtenerPorIdAsync(query.PlantillaId, cancellationToken)
            ?? throw new PlantillaExportacionNoEncontradaException(query.PlantillaId);

        return PlantillaExportacionDto.Desde(plantilla);
    }
}
