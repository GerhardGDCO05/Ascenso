using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para las configuraciones de recordatorio por programa y tipo de plazo.
/// </summary>
public interface IConfiguracionRecordatorioRepository
{
    Task<ConfiguracionRecordatorio?> ObtenerPorProgramaYTipoAsync(
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default);

    Task<ConfiguracionRecordatorio?> ObtenerSoloLecturaPorProgramaYTipoAsync(
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default);

    Task<IReadOnlyList<ConfiguracionRecordatorio>> ListarPorTipoAsync(
        TipoPlazoVencimiento tipoPlazo,
        CancellationToken ct = default);

    Task AgregarAsync(ConfiguracionRecordatorio configuracion, CancellationToken ct = default);
}
