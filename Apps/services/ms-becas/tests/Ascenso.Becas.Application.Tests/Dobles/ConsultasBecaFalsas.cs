using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;

namespace Ascenso.Becas.Application.Tests.Dobles;

/// <summary>
/// Modelo de lectura simulado para las consultas de becas.
/// </summary>
public sealed class ConsultasBecaFalsas : IConsultasBeca
{
    public Task<DestinoReporteAcademicoDto?> ObtenerDestinoReporteAsync(
        string codigoBeca, CancellationToken cancellationToken = default)
        => Task.FromResult<DestinoReporteAcademicoDto?>(null);

    public OfertaBecaDto? Oferta { get; set; }

    public RecursoOfertaDto? RecursoOferta { get; set; }

    public RecursoBecaDto? RecursoBeca { get; set; }

    public RecursoCompromisoDto? RecursoCompromiso { get; set; }

    public BecaDto? Beca { get; set; }

    public IReadOnlyList<BecaActivaDto> Activas { get; set; } = [];

    public PaginadoDto<OfertaResumenDto> OfertasPaginadas { get; set; } =
        new([], 1, 10, 0);

    public PaginadoDto<BecaResumenDto> BecasPaginadas { get; set; } =
        new([], 1, 10, 0);

    public PaginadoDto<DesembolsoListadoDto> DesembolsosPaginados { get; set; } =
        new([], 1, 10, 0);

    public IReadOnlyList<DatosPagoResumenDto> DatosPago { get; set; } = [];

    public PaginadoDto<RenovacionResumenDto> RenovacionesPaginadas { get; set; } =
        new([], 1, 10, 0);

    public PaginadoDto<PausaResumenDto> PausasPaginadas { get; set; } =
        new([], 1, 10, 0);

    public PaginadoDto<ReporteAcademicoResumenDto> ReportesAcademicosPaginados { get; set; } =
        new([], 1, 10, 0);

    public Guid? OfertaSolicitada { get; private set; }

    public Guid? RecursoOfertaSolicitado { get; private set; }

    public Guid? RecursoBecaSolicitado { get; private set; }

    public Guid? RecursoCompromisoSolicitado { get; private set; }

    public Guid? BecaSolicitada { get; private set; }

    public Guid? EstudianteSolicitado { get; private set; }

    public Guid? PeriodoSolicitado { get; private set; }

    public FiltroListadoOfertas? FiltroOfertasRecibido { get; private set; }

    public FiltroListadoBecas? FiltroBecasRecibido { get; private set; }

    public FiltroListadoDesembolsos? FiltroDesembolsosRecibido { get; private set; }

    public Guid? BecaDatosPagoSolicitada { get; private set; }

    public FiltroListadoRenovaciones? FiltroRenovacionesRecibido { get; private set; }

    public FiltroListadoPausas? FiltroPausasRecibido { get; private set; }

    public FiltroListadoReportesAcademicos? FiltroReportesAcademicosRecibido { get; private set; }

    public CancellationToken CancellationTokenRecibido { get; private set; }

    public Task<OfertaBecaDto?> ObtenerOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default)
    {
        OfertaSolicitada = ofertaId;
        return Task.FromResult(Oferta);
    }

    public Task<RecursoOfertaDto?> ObtenerRecursoOfertaAsync(
        Guid ofertaId,
        CancellationToken cancellationToken = default)
    {
        RecursoOfertaSolicitado = ofertaId;
        return Task.FromResult(RecursoOferta);
    }

    public Task<RecursoBecaDto?> ObtenerRecursoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
    {
        RecursoBecaSolicitado = becaId;
        return Task.FromResult(RecursoBeca);
    }

    public Task<RecursoCompromisoDto?> ObtenerRecursoCompromisoAsync(
        Guid compromisoId,
        CancellationToken cancellationToken = default)
    {
        RecursoCompromisoSolicitado = compromisoId;
        return Task.FromResult(RecursoCompromiso);
    }

    public Task<BecaDto?> ObtenerBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
    {
        BecaSolicitada = becaId;
        return Task.FromResult(Beca);
    }

    public Task<IReadOnlyList<BecaActivaDto>> ConsultarActivasAsync(
        Guid postulanteEstudianteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        EstudianteSolicitado = postulanteEstudianteId;
        PeriodoSolicitado = periodoAcademicoId;
        return Task.FromResult(Activas);
    }

    public Task<PaginadoDto<OfertaResumenDto>> ListarOfertasAsync(
        FiltroListadoOfertas filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroOfertasRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(OfertasPaginadas);
    }

    public Task<PaginadoDto<BecaResumenDto>> ListarBecasAsync(
        FiltroListadoBecas filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroBecasRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(BecasPaginadas);
    }

    public Task<PaginadoDto<DesembolsoListadoDto>> ListarDesembolsosAsync(
        FiltroListadoDesembolsos filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroDesembolsosRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(DesembolsosPaginados);
    }

    public Task<IReadOnlyList<DatosPagoResumenDto>> ListarDatosPagoAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
    {
        BecaDatosPagoSolicitada = becaId;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(DatosPago);
    }

    public Task<PaginadoDto<RenovacionResumenDto>> ListarRenovacionesAsync(
        FiltroListadoRenovaciones filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroRenovacionesRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(RenovacionesPaginadas);
    }

    public Task<PaginadoDto<PausaResumenDto>> ListarPausasAsync(
        FiltroListadoPausas filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroPausasRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(PausasPaginadas);
    }

    public Task<PaginadoDto<ReporteAcademicoResumenDto>> ListarReportesAcademicosAsync(
        FiltroListadoReportesAcademicos filtro,
        CancellationToken cancellationToken = default)
    {
        FiltroReportesAcademicosRecibido = filtro;
        CancellationTokenRecibido = cancellationToken;
        return Task.FromResult(ReportesAcademicosPaginados);
    }
}
