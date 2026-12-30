using Ascenso.Becas.Domain.SeguimientoAcademico.Agregados;

namespace Ascenso.Becas.Domain.Ports;

/// <summary>Persistencia de la raíz de seguimiento académico.</summary>
public interface IReporteAcademicoRepository
{
    Task<ReporteAcademico?> ObtenerPorIdAsync(
        Guid reporteId, CancellationToken cancellationToken = default);

    Task<ReporteAcademico?> ObtenerParaConsultaAsync(
        Guid reporteId, CancellationToken cancellationToken = default);

    Task<ReporteAcademico?> ObtenerPorEvaluacionParaConsultaAsync(
        Guid evaluacionId, CancellationToken cancellationToken = default);

    /// <summary>Última entrega del periodo, incluida la evidencia nueva tras una pausa.</summary>
    Task<ReporteAcademico?> ObtenerPorBecaYPeriodoParaConsultaAsync(
        Guid becaId, Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistePorBecaYPeriodoAsync(
        Guid becaId, Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    /// <summary>Evita una segunda entrega para la pausa o reutilizar una constancia anterior del periodo.</summary>
    Task<bool> ExisteEntregaDesdeOConComprobanteAsync(
        Guid becaId, Guid periodoAcademicoId, DateTimeOffset aprobacionPausa,
        string hashComprobante, CancellationToken cancellationToken = default);

    Task AgregarAsync(
        ReporteAcademico reporte, CancellationToken cancellationToken = default);

    /// <summary>Registra como nueva la evaluación creada sobre un reporte persistido.</summary>
    void PrepararNuevaEvaluacion(ReporteAcademico reporte);
}
