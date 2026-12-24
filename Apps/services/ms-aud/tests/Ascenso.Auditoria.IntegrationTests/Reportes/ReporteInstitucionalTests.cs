using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica contra PostgreSQL los indicadores del panel de Dirección (HU-34A).
/// Cada prueba usa su propio periodo para no mezclar datos.
/// </summary>
public sealed class ReporteInstitucionalTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _fecha = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;

    public ReporteInstitucionalTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_ConsolidarPostulantesBecariosYBalance_Cuando_HayHechosDeVariosProgramas()
    {
        var periodo = Guid.NewGuid();
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var becaActiva = Guid.NewGuid();
        var becaConcluida = Guid.NewGuid();

        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programaA, postulante: postulante);
        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programaA, postulante: postulante);
        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programaB, postulante: Guid.NewGuid());
        await RegistrarAsync(TipoHechoReporte.BecaActivada, periodo, programaA, beca: becaActiva);
        await RegistrarAsync(TipoHechoReporte.BecaActivada, periodo, programaB, beca: becaConcluida);
        await RegistrarAsync(TipoHechoReporte.BecaFinalizada, periodo, programaB, beca: becaConcluida);
        await RegistrarAsync(TipoHechoReporte.PresupuestoAsignado, periodo, programaA, monto: 10_000m);
        await RegistrarAsync(TipoHechoReporte.PresupuestoAsignado, periodo, programaB, monto: 5_000m);
        await RegistrarAsync(TipoHechoReporte.DesembolsoConfirmado, periodo, programaA, monto: 3_000m);
        await RegistrarAsync(TipoHechoReporte.DesembolsoRevertido, periodo, programaA, monto: 500m);
        await RegistrarAsync(TipoHechoReporte.PresupuestoAsignado, periodo, programaA, monto: 2_000m, moneda: "VES");

        var panel = await PanelAsync(new FiltroPanelInstitucional(periodo, null, null, null));

        Assert.Equal(2, panel.TotalPostulantes);
        Assert.Equal(1, panel.BecariosActivos);
        var usd = panel.Balances.Single(b => b.Moneda == "USD");
        Assert.Equal(15_000m, usd.PresupuestoAsignado);
        Assert.Equal(2_500m, usd.MontoDesembolsado);
        Assert.Equal(16.67m, usd.PorcentajeEjecutado);
        Assert.Equal(0m, panel.Balances.Single(b => b.Moneda == "VES").MontoDesembolsado);
        Assert.Equal(1, panel.PorPrograma.Single(p => p.ProgramaBecaId == programaA).BecariosActivos);
        Assert.Equal(0, panel.PorPrograma.Single(p => p.ProgramaBecaId == programaB).BecariosActivos);
    }

    [Fact]
    public async Task Debe_AplicarFiltrosDeUniversidadYCarrera_Cuando_DireccionFiltra()
    {
        var periodo = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var universidad = Guid.NewGuid();
        var carrera = Guid.NewGuid();
        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programa, postulante: Guid.NewGuid(), universidad: universidad, carrera: carrera);
        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programa, postulante: Guid.NewGuid(), universidad: universidad, carrera: Guid.NewGuid());
        await RegistrarAsync(TipoHechoReporte.PostulacionRecibida, periodo, programa, postulante: Guid.NewGuid(), universidad: Guid.NewGuid());

        var porUniversidad = await PanelAsync(new FiltroPanelInstitucional(periodo, universidad, null, null));
        var porCarrera = await PanelAsync(new FiltroPanelInstitucional(periodo, universidad, carrera, null));

        Assert.Equal(2, porUniversidad.TotalPostulantes);
        Assert.Equal(1, porCarrera.TotalPostulantes);
    }

    [Fact]
    public async Task Debe_ConservarElPresupuestoDelPrograma_Cuando_DireccionFiltraPorUniversidad()
    {
        var periodo = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var universidad = Guid.NewGuid();
        await RegistrarAsync(TipoHechoReporte.PresupuestoAsignado, periodo, programa, monto: 10_000m);
        await RegistrarAsync(TipoHechoReporte.DesembolsoConfirmado, periodo, programa, monto: 500m, universidad: universidad);
        await RegistrarAsync(TipoHechoReporte.DesembolsoConfirmado, periodo, programa, monto: 900m, universidad: Guid.NewGuid());

        var panel = await PanelAsync(new FiltroPanelInstitucional(periodo, universidad, null, null));

        var usd = panel.Balances.Single(b => b.Moneda == "USD");
        Assert.Equal(10_000m, usd.PresupuestoAsignado);
        Assert.Equal(500m, usd.MontoDesembolsado);
    }

    [Fact]
    public async Task Debe_RechazarModificaciones_Cuando_SeIntentaAlterarLaProyeccion()
    {
        await using var dbContext = _fixture.CrearDbContext();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("UPDATE audit.hecho_reporte_institucional SET monto = 1"));

        Assert.Contains("inmutable", excepcion.MessageText, StringComparison.Ordinal);
    }

    private async Task<PanelInstitucionalDto> PanelAsync(FiltroPanelInstitucional filtro)
    {
        await using var dbContext = _fixture.CrearDbContext();
        return await new ReporteInstitucionalLectura(dbContext).ObtenerPanelAsync(filtro, DateTimeOffset.UtcNow);
    }

    private async Task RegistrarAsync(
        TipoHechoReporte tipo,
        Guid periodo,
        Guid programa,
        Guid? postulante = null,
        Guid? beca = null,
        decimal? monto = null,
        string moneda = "USD",
        Guid? universidad = null,
        Guid? carrera = null)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await new RegistrarHechoReporteCommandHandler(
            new HechoReporteRepository(dbContext),
            new UnitOfWork(dbContext),
            TimeProvider.System).HandleAsync(new RegistrarHechoReporteCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ms-prueba",
                tipo,
                _fecha,
                programa,
                periodo,
                universidad,
                carrera,
                postulante,
                beca,
                monto,
                moneda));
    }
}
