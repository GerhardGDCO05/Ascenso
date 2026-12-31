using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Auditoria.Api.Controllers.v1;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.IntegrationTests.Api;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.AuditoriaExterna;

/// <summary>
/// Verifica de punta a punta contra PostgreSQL el paquete de auditoría externa (HU-36B):
/// filtros de la plantilla, ZIP descargado, huella, constancia y segundo factor.
/// </summary>
public sealed class PaquetesAuditoriaApiTests : IClassFixture<PostgreSqlAuditoriaFixture>, IDisposable
{
    private const string Permiso = "auditoria:exportar_externa";

    private readonly PostgreSqlAuditoriaFixture _fixture;
    private readonly FabricaApiAuditoria _fabrica;
    private readonly Guid _periodo = Guid.NewGuid();
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Guid _otroPrograma = Guid.NewGuid();
    private readonly Guid _universidad = Guid.NewGuid();
    private readonly Guid _otraUniversidad = Guid.NewGuid();

    public PaquetesAuditoriaApiTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
        _fabrica = new FabricaApiAuditoria(
            _ => { },
            new Dictionary<string, string> { ["ConnectionStrings:Auditoria"] = _fixture.CadenaConexion });
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_DescargarElPaqueteFiltradoYVerificable_Cuando_SePideConSegundoFactor()
    {
        await SembrarHechosAsync();
        using var cliente = Cliente(Permiso);
        var plantilla = await CrearPlantillaAsync(cliente, programas: [_programa], universidades: [_universidad]);

        var respuesta = await cliente.PostAsync(Uri($"/api/v1/auditoria-externa/plantillas/{plantilla.Id}/paquetes"), null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/zip", respuesta.Content.Headers.ContentType?.MediaType);
        var zip = await respuesta.Content.ReadAsByteArrayAsync();
        var hash = Convert.ToHexStringLower(SHA256.HashData(zip));
        Assert.Equal(hash, Assert.Single(respuesta.Headers.GetValues(PaquetesAuditoriaController.CabeceraHash)));
        // Programa y universidad filtrados: 500 − 100 (revertido); se excluyen la otra universidad y el otro programa.
        Assert.Equal("USD=400.00", Assert.Single(respuesta.Headers.GetValues(PaquetesAuditoriaController.CabeceraNeto)));

        using var archivo = new ZipArchive(new MemoryStream(zip));
        var desembolsos = Encoding.UTF8.GetString(Leer(archivo, "desembolsos.csv"));
        Assert.Equal(3, desembolsos.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("PRESUPUESTO_ASIGNADO", Encoding.UTF8.GetString(Leer(archivo, "respaldos_contables.csv")), StringComparison.Ordinal);

        var codigo = Assert.Single(respuesta.Headers.GetValues(PaquetesAuditoriaController.CabeceraCodigo));
        var constancia = await cliente.GetFromJsonAsync<PaqueteAuditoriaDto>(Uri($"/api/v1/auditoria-externa/paquetes/{codigo}"));
        Assert.Equal(hash, constancia!.HashSha256);
        Assert.True(constancia.Verificado2FAEnSolicitud);
        Assert.True(constancia.SumatoriaDesembolsosVerificada);
        Assert.Equal("USD=400.00", constancia.NetoDesembolsadoPorMoneda);
        Assert.Equal(1, constancia.NumeroBecarios);
        Assert.Equal(zip.LongLength, constancia.TamanioBytes);
    }

    [Fact]
    public async Task Debe_MarcarFinalizada_Cuando_LaBecaTerminoEnUnPeriodoFueraDeLaPlantilla()
    {
        var beca = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow.AddMinutes(-5);
        await using (var dbContext = _fixture.CrearDbContext())
        {
            dbContext.HechosReporte.AddRange(
                HechoReporteInstitucional.Registrar(Guid.NewGuid(), Guid.NewGuid(), "ms-bec", TipoHechoReporte.BecaActivada, ahora, _programa, _periodo, _universidad, null, Guid.NewGuid(), beca, null, null, ahora),
                HechoReporteInstitucional.Registrar(Guid.NewGuid(), Guid.NewGuid(), "ms-bec", TipoHechoReporte.BecaFinalizada, ahora, _programa, Guid.NewGuid(), _universidad, null, Guid.NewGuid(), beca, null, null, ahora));
            await dbContext.SaveChangesAsync();
        }

        using var cliente = Cliente(Permiso);
        var plantilla = await CrearPlantillaAsync(cliente, programas: [_programa], universidades: []);

        var respuesta = await cliente.PostAsync(Uri($"/api/v1/auditoria-externa/plantillas/{plantilla.Id}/paquetes"), null);

        using var archivo = new ZipArchive(new MemoryStream(await respuesta.Content.ReadAsByteArrayAsync()));
        var fila = Encoding.UTF8.GetString(Leer(archivo, "nomina_becarios.csv")).Split('\n').Single(l => l.StartsWith(beca.ToString(), StringComparison.Ordinal));
        Assert.Contains(",FINALIZADA,", fila, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_Responder401_Cuando_ElTokenNoRegistraSegundoFactor()
    {
        using var conTotp = Cliente(Permiso);
        var plantilla = await CrearPlantillaAsync(conTotp, programas: [], universidades: []);
        using var sinTotp = Cliente(Permiso, amr: "pwd");

        var respuesta = await sinTotp.PostAsync(Uri($"/api/v1/auditoria-externa/plantillas/{plantilla.Id}/paquetes"), null);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("SEGUNDO_FACTOR_REQUERIDO", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_LaPlantillaOElCodigoNoExisten()
    {
        using var cliente = Cliente(Permiso);

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.PostAsync(Uri($"/api/v1/auditoria-externa/plantillas/{Guid.NewGuid()}/paquetes"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Uri($"/api/v1/auditoria-externa/paquetes/{Guid.NewGuid()}"))).StatusCode);
    }

    [Fact]
    public async Task Debe_RechazarCambiosEnLaConstancia_Cuando_SeIntentaAlterarla()
    {
        using var cliente = Cliente(Permiso);
        var plantilla = await CrearPlantillaAsync(cliente, programas: [], universidades: []);
        var respuesta = await cliente.PostAsync(Uri($"/api/v1/auditoria-externa/plantillas/{plantilla.Id}/paquetes"), null);
        Assert.True(ReferenciaPublica.IntentarLeerCodigoVerificacion(Assert.Single(respuesta.Headers.GetValues(PaquetesAuditoriaController.CabeceraCodigo)), out var codigo));
        await using var dbContext = _fixture.CrearDbContext();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE audit.exportacion_auditoria_externa SET numero_becarios = 99 WHERE id = {codigo}"));

        Assert.Contains("inmutable", excepcion.MessageText, StringComparison.Ordinal);
    }

    private async Task SembrarHechosAsync()
    {
        var ahora = DateTimeOffset.UtcNow.AddMinutes(-5);
        var beca = Guid.NewGuid();
        HechoReporteInstitucional H(TipoHechoReporte tipo, Guid programa, Guid? universidad, Guid? becaId, decimal? monto)
            => HechoReporteInstitucional.Registrar(
                Guid.NewGuid(), Guid.NewGuid(), "ms-prg", tipo, ahora, programa, _periodo, universidad, null, Guid.NewGuid(), becaId, monto, monto is null ? null : "USD", ahora);

        await using var dbContext = _fixture.CrearDbContext();
        dbContext.HechosReporte.AddRange(
            H(TipoHechoReporte.PresupuestoAsignado, _programa, null, null, 10000m),
            H(TipoHechoReporte.BecaActivada, _programa, _universidad, beca, null),
            H(TipoHechoReporte.DesembolsoConfirmado, _programa, _universidad, beca, 500m),
            H(TipoHechoReporte.DesembolsoRevertido, _programa, _universidad, beca, 100m),
            H(TipoHechoReporte.DesembolsoConfirmado, _programa, _otraUniversidad, Guid.NewGuid(), 999m),
            H(TipoHechoReporte.DesembolsoConfirmado, _otroPrograma, _universidad, Guid.NewGuid(), 777m));
        await dbContext.SaveChangesAsync();
    }

    private async Task<PlantillaExportacionDto> CrearPlantillaAsync(HttpClient cliente, Guid[] programas, Guid[] universidades)
    {
        var respuesta = await cliente.PostAsJsonAsync(
            Uri("/api/v1/auditoria-externa/plantillas"),
            new PlantillaExportacionRequest($"Paquete {Guid.NewGuid():N}", [_periodo], programas, [], universidades, true, true, true, "xlsx"));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<PlantillaExportacionDto>())!;
    }

    private static byte[] Leer(ZipArchive archivo, string nombre)
    {
        using var flujo = archivo.GetEntry(nombre)!.Open();
        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return memoria.ToArray();
    }

    private static Uri Uri(string ruta) => new(ruta, UriKind.Relative);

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
