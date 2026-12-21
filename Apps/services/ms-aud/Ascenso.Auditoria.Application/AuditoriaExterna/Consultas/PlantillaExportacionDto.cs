using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;

/// <summary>
/// Plantilla de exportación para auditoría externa tal como la devuelve la API (HU-36A).
/// </summary>
public sealed record PlantillaExportacionDto(
    Guid Id,
    string NombrePlantilla,
    IReadOnlyList<Guid> PeriodosAcademicosIds,
    IReadOnlyList<Guid> ProgramasIds,
    IReadOnlyList<Guid> DonantesIds,
    IReadOnlyList<Guid> UniversidadesIds,
    bool IncluirResumenFondosDesembolsados,
    bool IncluirNominasBecarios,
    bool IncluirRespaldosContables,
    string FormatoPreferido,
    bool Activa,
    Guid CreadoPorUsuarioId,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion,
    int Version)
{
    public static PlantillaExportacionDto Desde(PlantillaExportacionAuditoria p)
    {
        ArgumentNullException.ThrowIfNull(p);

        return new PlantillaExportacionDto(
            p.Id,
            p.NombrePlantilla,
            p.PeriodosAcademicosIds,
            p.ProgramasIds,
            p.DonantesIds,
            p.UniversidadesIds,
            p.IncluirResumenFondosDesembolsados,
            p.IncluirNominasBecarios,
            p.IncluirRespaldosContables,
            p.FormatoPreferido.ACodigo(),
            p.Activa,
            p.UsuarioCreacionId,
            p.FechaCreacion,
            p.FechaUltimaModificacion,
            p.Version);
    }
}
