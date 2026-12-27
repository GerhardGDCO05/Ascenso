using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Programas;

/// <summary>Sin integración con <c>MS-PRG</c> no se conocen las fechas del calendario del programa.</summary>
internal sealed class CalendarioProgramaSinOperacion : ICalendarioProgramaClient
{
    public Task<DateOnly?> ObtenerFechaLimiteReporteAcademicoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken ct = default) =>
        Task.FromResult<DateOnly?>(null);

    public Task<DateOnly?> ObtenerFinVentanaRenovacionAsync(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken ct = default) =>
        Task.FromResult<DateOnly?>(null);
}
