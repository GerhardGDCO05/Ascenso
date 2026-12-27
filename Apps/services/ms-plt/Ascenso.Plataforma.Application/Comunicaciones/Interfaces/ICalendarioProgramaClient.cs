namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Puerto saliente hacia el calendario académico que <c>MS-PRG</c> asignó a un programa y periodo.
/// Alimenta los plazos de reporte académico y de solicitud de renovación de RF-30. Es tolerante:
/// devuelve <see langword="null"/> si el dato no existe o el servicio no está disponible.
/// </summary>
public interface ICalendarioProgramaClient
{
    Task<DateOnly?> ObtenerFechaLimiteReporteAcademicoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFinVentanaRenovacionAsync(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken ct = default);
}
