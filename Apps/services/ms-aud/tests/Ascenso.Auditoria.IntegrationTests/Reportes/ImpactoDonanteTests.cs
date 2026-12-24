using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica contra PostgreSQL el reporte de impacto a donantes y la protección de los
/// consentimientos (HU-33A). Cada prueba usa su propio donante y periodo.
/// </summary>
public sealed class ImpactoDonanteTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _fecha = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;
    private readonly Guid _periodo = Guid.NewGuid();
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Guid _donante = Guid.NewGuid();

    public ImpactoDonanteTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_ReportarBecariosEjecucionYPromedios_Cuando_ElDonanteFinanciaUnPrograma()
    {
        var carrera = Guid.NewGuid();
        var becas = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        await RegistrarAsync(TipoHechoReporte.FondoDonanteAsignado, monto: 10_000m, donante: _donante);
        foreach (var beca in becas)
        {
            await RegistrarAsync(TipoHechoReporte.BecaActivada, beca: beca, carrera: carrera, rango: "RANGO_1");
            await RegistrarAsync(TipoHechoReporte.ResultadoAcademicoRegistrado, beca: beca, promedio: 12m);
        }

        await RegistrarAsync(TipoHechoReporte.ResultadoAcademicoRegistrado, beca: becas[0], promedio: 18m, fecha: _fecha.AddMonths(3));
        await RegistrarAsync(TipoHechoReporte.BecaFinalizada, beca: becas[2]);
        await RegistrarAsync(TipoHechoReporte.DesembolsoConfirmado, beca: becas[0], monto: 3_000m);
        await RegistrarAsync(TipoHechoReporte.DesembolsoRevertido, beca: becas[0], monto: 500m);
        await RegistrarAsync(TipoHechoReporte.FondoDonanteAsignado, monto: 7_000m, donante: Guid.NewGuid(), programa: Guid.NewGuid());

        var reporte = await ReporteAsync();

        Assert.Equal([_programa], reporte.ProgramasFinanciados);
        Assert.Equal(3, reporte.NumeroBecariosFinanciados);
        Assert.Equal(2, reporte.BecariosActivos);
        var usd = Assert.Single(reporte.Ejecucion);
        Assert.Equal(10_000m, usd.TotalAportado);
        Assert.Equal(2_500m, usd.TotalDesembolsado);
        Assert.Equal(14m, reporte.PromedioAcademicoGeneral);
        Assert.Equal(3, Assert.Single(reporte.DistribucionPorCarrera).Becarios);
        Assert.Empty(reporte.CasosIndividuales);
    }

    [Fact]
    public async Task Debe_IncluirElCaso_Cuando_ElBecarioTieneConsentimientoVigenteParaEseDonante()
    {
        var beca = Guid.NewGuid();
        await RegistrarAsync(TipoHechoReporte.FondoDonanteAsignado, monto: 1_000m, donante: _donante);
        await RegistrarAsync(TipoHechoReporte.BecaActivada, beca: beca, rango: "RANGO_3");
        var vigente = await OtorgarAsync(beca, _donante);
        await OtorgarAsync(Guid.NewGuid(), _donante, revocar: true);
        await OtorgarAsync(beca, Guid.NewGuid());

        var reporte = await ReporteAsync();

        var caso = Assert.Single(reporte.CasosIndividuales);
        Assert.Equal(beca, caso.BecaId);
        Assert.Equal("RANGO_3", caso.RangoIngresoFamiliar);
        Assert.True(vigente.EstaVigente);
    }

    [Fact]
    public async Task Debe_DevolverReporteVacio_Cuando_ElDonanteNoFinanciaProgramas()
    {
        var reporte = await ReporteAsync();

        Assert.Equal(0, reporte.NumeroBecariosFinanciados);
        Assert.Empty(reporte.ProgramasFinanciados);
    }

    [Fact]
    public async Task Debe_ImpedirDosConsentimientosVigentes_Cuando_SonDeLaMismaBecaYDonante()
    {
        var beca = Guid.NewGuid();
        await OtorgarAsync(beca, _donante);

        await Assert.ThrowsAsync<DbUpdateException>(() => OtorgarAsync(beca, _donante));
    }

    [Fact]
    public async Task Debe_RechazarCambios_Cuando_SeIntentaReactivarOEliminarUnConsentimiento()
    {
        var revocado = await OtorgarAsync(Guid.NewGuid(), _donante, revocar: true);
        await using var dbContext = _fixture.CrearDbContext();

        var reactivar = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE audit.consentimiento_datos_becario SET revocado = false, fecha_revocacion = NULL WHERE id = {revocado.Id}"));
        var eliminar = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM audit.consentimiento_datos_becario WHERE id = {revocado.Id}"));

        Assert.Contains("inmutable", reactivar.MessageText, StringComparison.Ordinal);
        Assert.Contains("inmutable", eliminar.MessageText, StringComparison.Ordinal);
    }

    private async Task<Domain.Reportes.ObjetosValor.ReporteImpactoDonante> ReporteAsync()
    {
        await using var dbContext = _fixture.CrearDbContext();
        return await new ObtenerReporteImpactoDonanteQueryHandler(
            new ImpactoDonanteLectura(dbContext),
            new ConsentimientoDatosBecarioRepository(dbContext),
            TimeProvider.System).HandleAsync(new ObtenerReporteImpactoDonanteQuery(_donante, _periodo));
    }

    private async Task<ConsentimientoDatosBecario> OtorgarAsync(Guid beca, Guid donante, bool revocar = false)
    {
        var postulante = Guid.NewGuid();
        var consentimiento = ConsentimientoDatosBecario.Otorgar(postulante, beca, donante, "Mostrar mi caso", Guid.NewGuid(), DateTimeOffset.UtcNow);
        await using (var dbContext = _fixture.CrearDbContext())
        {
            await new ConsentimientoDatosBecarioRepository(dbContext).AgregarAsync(consentimiento);
            await dbContext.SaveChangesAsync();
        }

        if (revocar)
        {
            await using var dbContext = _fixture.CrearDbContext();
            var guardado = await new ConsentimientoDatosBecarioRepository(dbContext).ObtenerPorIdAsync(consentimiento.Id);
            guardado!.Revocar(postulante, Guid.NewGuid(), DateTimeOffset.UtcNow);
            await dbContext.SaveChangesAsync();
            return guardado;
        }

        return consentimiento;
    }

    private async Task RegistrarAsync(
        TipoHechoReporte tipo,
        Guid? beca = null,
        decimal? monto = null,
        Guid? donante = null,
        Guid? carrera = null,
        string? rango = null,
        decimal? promedio = null,
        Guid? programa = null,
        DateTimeOffset? fecha = null)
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
                fecha ?? _fecha,
                programa ?? _programa,
                _periodo,
                null,
                carrera,
                null,
                beca,
                monto,
                monto is null ? null : "USD",
                donante,
                rango,
                promedio));
    }
}
