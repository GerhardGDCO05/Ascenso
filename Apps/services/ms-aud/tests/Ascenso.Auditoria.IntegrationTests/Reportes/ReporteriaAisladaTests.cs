using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica contra PostgreSQL que la reportería corre aislada de la operación diaria:
/// solo lectura, con tiempo máximo por consulta y servida desde cortes (HU-34B).
/// </summary>
public sealed class ReporteriaAisladaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private readonly PostgreSqlAuditoriaFixture _fixture;

    public ReporteriaAisladaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_RechazarEscrituras_Cuando_SeUsaLaConexionDeReporteria()
    {
        await using var dbContext = new FabricaContextoReportes(_fixture.CadenaConexion, new OpcionesReporteria()).Crear();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("CREATE TABLE audit.prueba_reporteria (id int)"));

        Assert.Equal(PostgresErrorCodes.ReadOnlySqlTransaction, excepcion.SqlState);
    }

    [Fact]
    public async Task Debe_CancelarLaConsulta_Cuando_SuperaElTiempoMaximo()
    {
        await using var dbContext = new FabricaContextoReportes(
            _fixture.CadenaConexion,
            new OpcionesReporteria { TiempoMaximoConsultaSegundos = 1 }).Crear();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("SELECT pg_sleep(3)"));

        Assert.Equal(PostgresErrorCodes.QueryCanceled, excepcion.SqlState);
    }

    [Fact]
    public async Task Debe_IdentificarLasConexionesYLimitarSuPool_Cuando_SeCreaLaFabrica()
    {
        var cadena = new NpgsqlConnectionStringBuilder(new FabricaContextoReportes(
            _fixture.CadenaConexion,
            new OpcionesReporteria { ConsultasSimultaneasMaximas = 3 }).CadenaConexion);

        Assert.Equal(FabricaContextoReportes.NombreAplicacion, cadena.ApplicationName);
        Assert.Equal(3, cadena.MaxPoolSize);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Debe_ServirElPanelDesdeElCorte_Cuando_SeRegistraLaPersistencia()
    {
        var periodo = Guid.NewGuid();
        await RegistrarPostulacionAsync(periodo);
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarPersistenciaAuditoria(_fixture.CadenaConexion, new OpcionesReporteria());
        await using var proveedor = servicios.BuildServiceProvider(true);

        var lectura = proveedor.GetRequiredService<IReporteInstitucionalLectura>();
        var filtro = new FiltroPanelInstitucional(periodo, null, null, null);
        var panel = await lectura.ObtenerPanelAsync(filtro, DateTimeOffset.UtcNow);
        await RegistrarPostulacionAsync(periodo);
        var mismoCorte = await lectura.ObtenerPanelAsync(filtro, DateTimeOffset.UtcNow);

        Assert.IsType<CorteReporteInstitucional>(lectura);
        Assert.Contains(proveedor.GetServices<IHostedService>(), s => s is ActualizadorCorteInstitucional);
        Assert.Equal(1, panel.TotalPostulantes);
        Assert.Equal(panel, mismoCorte);
    }

    private async Task RegistrarPostulacionAsync(Guid periodo)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await new RegistrarHechoReporteCommandHandler(
            new HechoReporteRepository(dbContext),
            new UnitOfWork(dbContext),
            TimeProvider.System).HandleAsync(new RegistrarHechoReporteCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ms-pos",
                TipoHechoReporte.PostulacionRecibida,
                DateTimeOffset.UtcNow,
                Guid.NewGuid(),
                periodo,
                null,
                null,
                Guid.NewGuid(),
                null,
                null,
                null));
    }
}
