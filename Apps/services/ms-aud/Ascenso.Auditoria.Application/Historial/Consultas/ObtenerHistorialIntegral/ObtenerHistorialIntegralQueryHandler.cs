using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Domain.Historial.Servicios;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;

/// <summary>
/// Arma la ficha de la persona, aplica la regla de no doble beneficio activo y deja
/// constancia de la consulta administrativa antes de responder.
/// </summary>
public sealed class ObtenerHistorialIntegralQueryHandler
{
    private readonly IHistorialBecarioLectura _lectura;
    private readonly IRegistroAccesoConsultaRepository _accesos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ObtenerHistorialIntegralQueryHandler(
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

    public async Task<FichaHistorialDto> HandleAsync(
        ObtenerHistorialIntegralQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.PostulanteEstudianteId == Guid.Empty)
        {
            throw new ConsultaInvalidaException("El postulante o becario a consultar es obligatorio.");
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
                query.PostulanteEstudianteId,
                $"periodoId={query.PeriodoAcademicoId?.ToString() ?? "*"};pagina={query.Pagina}",
                _timeProvider.GetUtcNow()),
            cancellationToken);

        var becas = await _lectura.ObtenerEstadosBecasAsync(query.PostulanteEstudianteId, cancellationToken);
        var hechos = await _lectura.ObtenerPorPostulanteAsync(
            query.PostulanteEstudianteId,
            query.PeriodoAcademicoId,
            query.Pagina,
            query.TamanoPagina,
            cancellationToken);

        var alertas = DetectorDobleBeneficio
            .Detectar(becas.Select(beca => new EstadoBecaVigente(
                beca.BecaId,
                beca.CadenaBecaId,
                beca.ProgramaBecaId,
                beca.PeriodoAcademicoId,
                beca.EstadoActual,
                beca.FechaUltimoCambio)))
            .Select(alerta => new AlertaDobleBeneficioDto(alerta.PeriodoAcademicoId, alerta.BecaIds, alerta.ProgramaBecaIds))
            .ToList();

        return new FichaHistorialDto(query.PostulanteEstudianteId, becas, hechos, alertas);
    }
}
