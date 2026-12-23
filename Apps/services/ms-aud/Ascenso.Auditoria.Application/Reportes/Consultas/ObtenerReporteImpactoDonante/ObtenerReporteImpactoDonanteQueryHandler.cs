using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Ascenso.Auditoria.Domain.Reportes.Servicios;

namespace Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;

/// <summary>
/// Reporte de impacto de un donante, opcionalmente de un periodo o de un programa (HU-33A).
/// </summary>
public sealed record ObtenerReporteImpactoDonanteQuery(
    Guid DonanteId,
    Guid? PeriodoAcademicoId = null,
    Guid? ProgramaBecaId = null);

/// <summary>
/// Reúne los datos del donante y los consentimientos vigentes, y delega en
/// <see cref="GeneradorReporteImpacto"/> la anonimización.
/// </summary>
public sealed class ObtenerReporteImpactoDonanteQueryHandler
{
    private readonly IImpactoDonanteLectura _lectura;
    private readonly IConsentimientoDatosBecarioRepository _consentimientos;
    private readonly TimeProvider _timeProvider;

    public ObtenerReporteImpactoDonanteQueryHandler(
        IImpactoDonanteLectura lectura,
        IConsentimientoDatosBecarioRepository consentimientos,
        TimeProvider timeProvider)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
        _consentimientos = consentimientos ?? throw new ArgumentNullException(nameof(consentimientos));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ReporteImpactoDonante> HandleAsync(
        ObtenerReporteImpactoDonanteQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.DonanteId == Guid.Empty)
        {
            throw new ConsultaInvalidaException("El donante es obligatorio.");
        }

        var fechaCorte = _timeProvider.GetUtcNow();
        var datos = await _lectura.ObtenerDatosAsync(query.DonanteId, query.PeriodoAcademicoId, query.ProgramaBecaId, cancellationToken);
        var consentidas = await _consentimientos.ObtenerBecasConConsentimientoVigenteAsync(query.DonanteId, cancellationToken);

        return GeneradorReporteImpacto.Generar(datos, consentidas, fechaCorte);
    }
}
