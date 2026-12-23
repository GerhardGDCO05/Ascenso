using System.Net;
using System.Net.Http.Json;
using Ascenso.Auditoria.Api.Controllers.v1;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.IntegrationTests.Api;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.AuditoriaExterna;

/// <summary>
/// Verifica por API las plantillas de exportación para auditoría externa (HU-36A): permiso,
/// segundo factor, validaciones y persistencia en PostgreSQL.
/// </summary>
public sealed class PlantillasExportacionApiTests : IClassFixture<PostgreSqlAuditoriaFixture>, IDisposable
{
    private const string Permiso = "auditoria:exportar_externa";
    private const string Ruta = "/api/v1/auditoria-externa/plantillas";

    private readonly PostgreSqlAuditoriaFixture _fixture;
    private readonly FabricaApiAuditoria _fabrica;

    public PlantillasExportacionApiTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
        _fabrica = new FabricaApiAuditoria(
            _ => { },
            new Dictionary<string, string> { ["ConnectionStrings:Auditoria"] = _fixture.CadenaConexion });
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder401SegundoFactor_Cuando_ElTokenNoRegistraTotp()
    {
        using var cliente = Cliente(Permiso, amr: "[\"pwd\"]");

        var respuesta = await cliente.GetAsync(Uri(Ruta));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("SEGUNDO_FACTOR_REQUERIDO", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_Responder403_Cuando_FaltaElPermisoAunqueTengaSegundoFactor()
    {
        using var cliente = Cliente("reportes:leer_institucional");

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Uri(Ruta))).StatusCode);
    }

    [Fact]
    public async Task Debe_CrearActualizarYDesactivar_Cuando_ElUsuarioTienePermisoYSegundoFactor()
    {
        using var cliente = Cliente(Permiso);
        var nombre = $"Auditoría {Guid.NewGuid():N}";

        var creada = await cliente.PostAsJsonAsync(Uri(Ruta), Solicitud(nombre));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var plantilla = (await creada.Content.ReadFromJsonAsync<PlantillaExportacionDto>())!;
        Assert.Equal("XLSX", plantilla.FormatoPreferido);

        var actualizada = await cliente.PutAsJsonAsync(Uri($"{Ruta}/{plantilla.Id}"), Solicitud(nombre, formato: "pdf"));
        Assert.Equal(HttpStatusCode.OK, actualizada.StatusCode);
        Assert.Equal("PDF", (await actualizada.Content.ReadFromJsonAsync<PlantillaExportacionDto>())!.FormatoPreferido);

        Assert.Contains(await cliente.GetFromJsonAsync<List<PlantillaExportacionDto>>(Uri(Ruta)) ?? [], p => p.Id == plantilla.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsync(Uri($"{Ruta}/{plantilla.Id}/desactivacion"), null)).StatusCode);
        Assert.DoesNotContain(await cliente.GetFromJsonAsync<List<PlantillaExportacionDto>>(Uri(Ruta)) ?? [], p => p.Id == plantilla.Id);
        Assert.Contains(await cliente.GetFromJsonAsync<List<PlantillaExportacionDto>>(Uri($"{Ruta}?incluirInactivas=true")) ?? [], p => p.Id == plantilla.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PutAsJsonAsync(Uri($"{Ruta}/{plantilla.Id}"), Solicitud(nombre))).StatusCode);
    }

    [Fact]
    public async Task Debe_Responder409_Cuando_ElNombreYaEstaEnUso()
    {
        using var cliente = Cliente(Permiso);
        var nombre = $"Duplicada {Guid.NewGuid():N}";
        await cliente.PostAsJsonAsync(Uri(Ruta), Solicitud(nombre));

        var respuesta = await cliente.PostAsJsonAsync(Uri(Ruta), Solicitud(nombre));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("PLANTILLA_EXPORTACION_DUPLICADA", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("docx", "FORMATO_EXPORTACION_INVALIDO")]
    [InlineData("pdf", "PLANTILLA_EXPORTACION_INVALIDA")]
    public async Task Debe_Responder400_Cuando_LosParametrosSonInvalidos(string formato, string codigo)
    {
        using var cliente = Cliente(Permiso);
        var solicitud = Solicitud($"Inválida {Guid.NewGuid():N}", formato) with { PeriodosAcademicosIds = formato == "pdf" ? [] : [Guid.NewGuid()] };

        var respuesta = await cliente.PostAsJsonAsync(Uri(Ruta), solicitud);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(codigo, await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_LaPlantillaNoExiste()
    {
        using var cliente = Cliente(Permiso);

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Uri($"{Ruta}/{Guid.NewGuid()}"))).StatusCode);
    }

    [Fact]
    public async Task Debe_ImpedirElBorradoEnBaseDeDatos_Cuando_SeIntentaEliminarUnaPlantilla()
    {
        using var cliente = Cliente(Permiso);
        var creada = await cliente.PostAsJsonAsync(Uri(Ruta), Solicitud($"Protegida {Guid.NewGuid():N}"));
        var plantilla = (await creada.Content.ReadFromJsonAsync<PlantillaExportacionDto>())!;
        await using var dbContext = _fixture.CrearDbContext();

        await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM audit.plantilla_exportacion_auditoria WHERE id = {plantilla.Id}"));
    }

    private static Uri Uri(string ruta) => new(ruta, UriKind.Relative);

    private static PlantillaExportacionRequest Solicitud(string nombre, string formato = "xlsx")
        => new(nombre, [Guid.NewGuid()], [Guid.NewGuid()], [], null, true, true, false, formato);

    private HttpClient Cliente(string permisos, string amr = "[\"pwd\",\"totp\"]")
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, "AUDITOR_EXTERNO");
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraAmr, amr);
        return cliente;
    }
}
