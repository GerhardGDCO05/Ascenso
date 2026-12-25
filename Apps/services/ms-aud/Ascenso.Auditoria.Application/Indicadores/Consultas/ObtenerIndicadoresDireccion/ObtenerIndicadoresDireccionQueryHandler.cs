using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;

namespace Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;

/// <summary>
/// Valida los filtros de consulta del panel de indicadores de Dirección y delega la lectura
/// de solo lectura al puerto <see cref="IIndicadoresDireccionLectura"/> (RF-40 / HU 40.1).
/// </summary>
public sealed class ObtenerIndicadoresDireccionQueryHandler
{
    private readonly IIndicadoresDireccionLectura _lectura;

    public ObtenerIndicadoresDireccionQueryHandler(IIndicadoresDireccionLectura lectura)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
    }

    public Task<PanelIndicadoresDireccionDto> HandleAsync(
        ObtenerIndicadoresDireccionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        string? monedaNormalizada = null;
        if (!string.IsNullOrWhiteSpace(query.Moneda))
        {
            if (!IndicadorDireccionPresupuesto.TryNormalizarMoneda(query.Moneda, out var monedaValida))
            {
                throw new ConsultaInvalidaException(
                    "El código de moneda debe ser un código ISO 4217 de tres letras (por ejemplo, USD).");
            }

            monedaNormalizada = monedaValida;
        }

        return _lectura.ObtenerPanelAsync(
            new FiltroIndicadoresDireccion(
                query.PeriodoAcademicoId,
                query.ProgramaBecaId,
                monedaNormalizada),
            cancellationToken);
    }
}
