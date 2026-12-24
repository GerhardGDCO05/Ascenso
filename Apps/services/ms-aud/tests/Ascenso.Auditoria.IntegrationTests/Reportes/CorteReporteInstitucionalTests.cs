using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica los cortes precalculados, el límite de consultas simultáneas y el
/// actualizador en segundo plano del panel de Dirección (HU-34B).
/// </summary>
public sealed class CorteReporteInstitucionalTests
{
    private static readonly OpcionesReporteria _opciones = new()
    {
        VigenciaCorteSegundos = 60,
        IntervaloActualizacionSegundos = 60,
        ConsultasSimultaneasMaximas = 1,
        MaximoCortesEnMemoria = 2,
    };

    private readonly RelojManual _reloj = new(new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Debe_ReutilizarElCorte_Cuando_SigueVigente()
    {
        var calculos = 0;
        using var corte = new CorteReporteInstitucional(
            (_, fecha, _) => { calculos++; return Task.FromResult(Panel(fecha)); }, _opciones, _reloj);

        var primero = await corte.ObtenerPanelAsync(CorteReporteInstitucional.FiltroGlobal, _reloj.GetUtcNow());
        _reloj.Avanzar(TimeSpan.FromSeconds(59));
        var segundo = await corte.ObtenerPanelAsync(CorteReporteInstitucional.FiltroGlobal, _reloj.GetUtcNow());

        Assert.Equal(1, calculos);
        Assert.Equal(primero.FechaCorte, segundo.FechaCorte);
    }

    [Fact]
    public async Task Debe_RecalcularConNuevaFechaDeCorte_Cuando_ElCorteVence()
    {
        var calculos = 0;
        using var corte = new CorteReporteInstitucional(
            (_, fecha, _) => { calculos++; return Task.FromResult(Panel(fecha)); }, _opciones, _reloj);

        await corte.ObtenerPanelAsync(CorteReporteInstitucional.FiltroGlobal, _reloj.GetUtcNow());
        _reloj.Avanzar(TimeSpan.FromSeconds(61));
        var nuevo = await corte.ObtenerPanelAsync(CorteReporteInstitucional.FiltroGlobal, _reloj.GetUtcNow());

        Assert.Equal(2, calculos);
        Assert.Equal(_reloj.GetUtcNow(), nuevo.FechaCorte);
    }

    [Fact]
    public async Task Debe_GuardarCortesPorFiltro_Cuando_DireccionFiltraPorDimensiones()
    {
        var filtrosCalculados = new List<FiltroPanelInstitucional>();
        using var corte = new CorteReporteInstitucional(
            (filtro, fecha, _) => { filtrosCalculados.Add(filtro); return Task.FromResult(Panel(fecha)); }, _opciones, _reloj);
        var porPeriodo = new FiltroPanelInstitucional(Guid.NewGuid(), null, null, null);

        await corte.ObtenerPanelAsync(porPeriodo, _reloj.GetUtcNow());
        await corte.ObtenerPanelAsync(porPeriodo with { }, _reloj.GetUtcNow());
        await corte.ObtenerPanelAsync(CorteReporteInstitucional.FiltroGlobal, _reloj.GetUtcNow());

        Assert.Equal([porPeriodo, CorteReporteInstitucional.FiltroGlobal], filtrosCalculados);
    }

    [Fact]
    public async Task Debe_LimitarLasConsultasSimultaneas_Cuando_VariosUsuariosPidenFiltrosDistintos()
    {
        var enCurso = 0;
        var maximoObservado = 0;
        using var corte = new CorteReporteInstitucional(
            async (_, fecha, ct) =>
            {
                var actual = Interlocked.Increment(ref enCurso);
                maximoObservado = Math.Max(maximoObservado, actual);
                await Task.Delay(30, ct);
                Interlocked.Decrement(ref enCurso);
                return Panel(fecha);
            },
            _opciones,
            _reloj);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            corte.ObtenerPanelAsync(new FiltroPanelInstitucional(Guid.NewGuid(), null, null, null), _reloj.GetUtcNow())));

        Assert.Equal(1, maximoObservado);
    }

    [Fact]
    public async Task Debe_RecalcularElCorteGlobalEnSegundoPlano_Cuando_IniciaElServicio()
    {
        var calculado = new TaskCompletionSource<FiltroPanelInstitucional>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var corte = new CorteReporteInstitucional(
            (filtro, fecha, _) => { calculado.TrySetResult(filtro); return Task.FromResult(Panel(fecha)); }, _opciones, _reloj);
        using var actualizador = new ActualizadorCorteInstitucional(
            corte, _opciones, _reloj, NullLogger<ActualizadorCorteInstitucional>.Instance);

        await actualizador.StartAsync(CancellationToken.None);
        var filtro = await calculado.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await actualizador.StopAsync(CancellationToken.None);

        Assert.Equal(CorteReporteInstitucional.FiltroGlobal, filtro);
    }

    [Fact]
    public async Task Debe_SeguirFuncionando_Cuando_ElCalculoEnSegundoPlanoFalla()
    {
        var intentado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var corte = new CorteReporteInstitucional(
            (_, _, _) => { intentado.TrySetResult(); throw new InvalidOperationException("base no disponible"); }, _opciones, _reloj);
        using var actualizador = new ActualizadorCorteInstitucional(
            corte, _opciones, _reloj, NullLogger<ActualizadorCorteInstitucional>.Instance);

        await actualizador.StartAsync(CancellationToken.None);
        await intentado.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(actualizador.ExecuteTask!.IsFaulted);
        await actualizador.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Debe_RechazarOpcionesInvalidas_Cuando_ElIntervaloNoEsPositivo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OpcionesReporteria { IntervaloActualizacionSegundos = 0 }.Validar());
    }

    private static PanelInstitucionalDto Panel(DateTimeOffset fechaCorte) => new(0, 0, [], [], fechaCorte);

    private sealed class RelojManual : TimeProvider
    {
        private DateTimeOffset _ahora;

        public RelojManual(DateTimeOffset ahora)
        {
            _ahora = ahora;
        }

        public override DateTimeOffset GetUtcNow() => _ahora;

        public void Avanzar(TimeSpan tiempo) => _ahora += tiempo;
    }
}
