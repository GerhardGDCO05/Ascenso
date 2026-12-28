using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>
/// Consultas de lectura del otorgamiento. Devuelve DTOs desacoplados del
/// modelo de persistencia.
/// </summary>
public interface IConsultasBeca
{
    Task<DestinoReporteAcademicoDto?> ObtenerDestinoReporteAsync(
        string codigoBeca, CancellationToken cancellationToken = default);

    Task<OfertaBecaDto?> ObtenerOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene los identificadores de programa y postulante de una oferta para
    /// que la capa HTTP evalúe las políticas de autorización basadas en
    /// recurso. Devuelve <c>null</c> cuando la oferta no existe.
    /// </summary>
    Task<RecursoOfertaDto?> ObtenerRecursoOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene los identificadores de programa y postulante de una beca para
    /// que la capa HTTP evalúe las políticas de autorización basadas en
    /// recurso. Devuelve <c>null</c> cuando la beca no existe.
    /// </summary>
    Task<RecursoBecaDto?> ObtenerRecursoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene los identificadores de la beca, el programa y el postulante de
    /// un compromiso para que la capa HTTP evalúe las políticas de
    /// autorización basadas en recurso. Devuelve <c>null</c> cuando el
    /// compromiso no existe.
    /// </summary>
    Task<RecursoCompromisoDto?> ObtenerRecursoCompromisoAsync(
        Guid compromisoId,
        CancellationToken cancellationToken = default);

    Task<BecaDto?> ObtenerBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BecaActivaDto>> ConsultarActivasAsync(
        Guid postulanteEstudianteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada las ofertas de beca visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<OfertaResumenDto>> ListarOfertasAsync(
        FiltroListadoOfertas filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada las becas visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<BecaResumenDto>> ListarBecasAsync(
        FiltroListadoBecas filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada las cuotas de desembolso visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<DesembolsoListadoDto>> ListarDesembolsosAsync(
        FiltroListadoDesembolsos filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista los metadatos seguros de las cuentas de pago de una beca sin exponer datos cifrados ni completos.
    /// </summary>
    Task<IReadOnlyList<DatosPagoResumenDto>> ListarDatosPagoAsync(
        Guid becaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada las solicitudes de renovación visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<RenovacionResumenDto>> ListarRenovacionesAsync(
        FiltroListadoRenovaciones filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada las solicitudes de pausa visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<PausaResumenDto>> ListarPausasAsync(
        FiltroListadoPausas filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista de forma paginada y filtrada los reportes académicos visibles según el alcance indicado.
    /// </summary>
    Task<PaginadoDto<ReporteAcademicoResumenDto>> ListarReportesAcademicosAsync(
        FiltroListadoReportesAcademicos filtro,
        CancellationToken cancellationToken = default);
}
