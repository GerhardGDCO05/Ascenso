using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Historial.Consultas.BuscarBecarios;

/// <summary>
/// Lista las becas de un programa o periodo con su último estado y deja constancia
/// de la consulta administrativa.
/// </summary>
public sealed class BuscarBecariosQueryHandler
{
    private readonly IHistorialBecarioLectura _lectura;
    private readonly IRegistroAccesoConsultaRepository _accesos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public BuscarBecariosQueryHandler(
        IHistorialBecarioLectura lectura,
        IRegistroAccesoConsultaRepository accesos,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
        _accesos = accesos ?? throw new ArgumentNullException(nameof(accesos));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<PaginaResultado<EstadoBecaDto>> HandleAsync(
        BuscarBecariosQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId is null && query.PeriodoAcademicoId is null)
        {
            throw new ConsultaInvalidaException("Debe indicar el programa de becas o el periodo académico.");
        }

        if (query.ConsultorId == Guid.Empty)
        {
            throw new ConsultaInvalidaException("El usuario que consulta debe estar identificado.");
        }

        ValidacionPaginacion.Validar(query.Pagina, query.TamanoPagina);

        await RegistroDeAcceso.RegistrarAsync(
            _accesos,
            _unitOfWork,
            RegistroAccesoConsulta.Registrar(
                query.ConsultorId,
                query.RolesConsultor,
                postulanteConsultadoId: null,
                $"programaId={query.ProgramaBecaId?.ToString() ?? "*"};periodoId={query.PeriodoAcademicoId?.ToString() ?? "*"};pagina={query.Pagina}",
                _timeProvider.GetUtcNow()),
            cancellationToken);

        return await _lectura.BuscarBecasAsync(
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            query.Pagina,
            query.TamanoPagina,
            cancellationToken);
    }
}
