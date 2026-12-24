using System.Collections.Concurrent;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Puertos;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Cálculo real del panel sobre la base de reportería.
/// </summary>
public delegate Task<PanelInstitucionalDto> CalculoPanelInstitucional(
    FiltroPanelInstitucional filtro,
    DateTimeOffset fechaCorte,
    CancellationToken cancellationToken);

/// <summary>
/// Sirve el panel de Dirección desde cortes precalculados (HU-34B). Un corte se reutiliza
/// mientras está vigente, y nunca se ejecutan más consultas de reportería a la vez que
/// las configuradas. La fecha de corte de cada respuesta indica cuándo se calcularon los datos.
/// </summary>
public sealed class CorteReporteInstitucional : IReporteInstitucionalLectura, IDisposable
{
    /// <summary>Filtro sin dimensiones: el corte global que se recalcula en segundo plano.</summary>
    public static readonly FiltroPanelInstitucional FiltroGlobal = new(null, null, null, null);

    private readonly CalculoPanelInstitucional _calcular;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _vigencia;
    private readonly int _maximoCortes;
    private readonly SemaphoreSlim _limite;
    private readonly ConcurrentDictionary<FiltroPanelInstitucional, PanelInstitucionalDto> _cortes = new();

    public CorteReporteInstitucional(
        CalculoPanelInstitucional calcular,
        OpcionesReporteria opciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        opciones.Validar();

        _calcular = calcular ?? throw new ArgumentNullException(nameof(calcular));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _vigencia = TimeSpan.FromSeconds(opciones.VigenciaCorteSegundos);
        _maximoCortes = opciones.MaximoCortesEnMemoria;
        _limite = new SemaphoreSlim(opciones.ConsultasSimultaneasMaximas, opciones.ConsultasSimultaneasMaximas);
    }

    public Task<PanelInstitucionalDto> ObtenerPanelAsync(
        FiltroPanelInstitucional filtro,
        DateTimeOffset fechaCorte,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        return TryObtenerVigente(filtro, out var corte)
            ? Task.FromResult(corte)
            : CalcularAsync(filtro, forzar: false, cancellationToken);
    }

    /// <summary>
    /// Recalcula el corte aunque siga vigente. Lo usa el actualizador en segundo plano.
    /// </summary>
    public Task<PanelInstitucionalDto> RecalcularAsync(
        FiltroPanelInstitucional filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        return CalcularAsync(filtro, forzar: true, cancellationToken);
    }

    public void Dispose() => _limite.Dispose();

    private async Task<PanelInstitucionalDto> CalcularAsync(
        FiltroPanelInstitucional filtro,
        bool forzar,
        CancellationToken cancellationToken)
    {
        await _limite.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Mientras se esperaba turno, otra consulta pudo calcular el mismo corte.
            if (!forzar && TryObtenerVigente(filtro, out var corte))
            {
                return corte;
            }

            var panel = await _calcular(filtro, _timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            Guardar(filtro, panel);
            return panel;
        }
        finally
        {
            _limite.Release();
        }
    }

    private bool TryObtenerVigente(FiltroPanelInstitucional filtro, out PanelInstitucionalDto corte)
        => _cortes.TryGetValue(filtro, out corte!) && EstaVigente(corte);

    private bool EstaVigente(PanelInstitucionalDto corte)
        => _timeProvider.GetUtcNow() - corte.FechaCorte < _vigencia;

    private void Guardar(FiltroPanelInstitucional filtro, PanelInstitucionalDto panel)
    {
        if (_cortes.Count >= _maximoCortes && !_cortes.ContainsKey(filtro))
        {
            foreach (var vencido in _cortes.Where(c => !EstaVigente(c.Value)).Select(c => c.Key).ToList())
            {
                _cortes.TryRemove(vencido, out _);
            }

            if (_cortes.Count >= _maximoCortes)
            {
                return;
            }
        }

        _cortes[filtro] = panel;
    }
}
