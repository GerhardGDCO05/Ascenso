using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerExportacion;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Auditoria.IntegrationTests.Api;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Verifica por API la exportación con sello (<c>reportes:exportar_impacto_donante</c>) y la
/// constancia contra PostgreSQL (HU-33B).
/// </summary>
public sealed class ExportacionImpactoApiTests : IClassFixture<PostgreSqlAuditoriaFixture>, IDisposable
{
    private static readonly Guid _donante = Guid.NewGuid();

    private readonly PostgreSqlAuditoriaFixture _fixture;
    private readonly FabricaApiAuditoria _fabrica;

    public ExportacionImpactoApiTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
        var lectura = Substitute.For<IImpactoDonanteLectura>();
        lectura.ObtenerDatosAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(llamada => new DatosImpactoDonante(llamada.ArgAt<Guid>(0), [], [new MontoPorMoneda("USD", 100m)], [], []));
        _fabrica = new FabricaApiAuditoria(
            servicios => servicios.Replace(ServiceDescriptor.Scoped(_ => lectura)),
            new Dictionary<string, string> { ["ConnectionStrings:Auditoria"] = _fixture.CadenaConexion });
    }

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Debe_Responder403_Cuando_SoloPuedeLeerElReporte()
    {
        using var cliente = Cliente("reportes:leer_impacto_donante");

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta($"/api/v1/reportes/donantes/{_donante}/impacto/exportacion?formato=pdf"))).StatusCode);
    }

    [Fact]
    public async Task Debe_Responder400_Cuando_ElFormatoNoExiste()
    {
        using var cliente = Cliente("reportes:exportar_impacto_donante");

        var respuesta = await cliente.GetAsync(Ruta($"/api/v1/reportes/donantes/{_donante}/impacto/exportacion?formato=docx"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("FORMATO_EXPORTACION_INVALIDO", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Debe_DescargarElArchivoYPermitirVerificarlo_Cuando_SeExportaEnExcel()
    {
        using var cliente = Cliente("reportes:exportar_impacto_donante,reportes:leer_impacto_donante");

        var respuesta = await cliente.GetAsync(Ruta($"/api/v1/reportes/donantes/{_donante}/impacto/exportacion?formato=xlsx"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", respuesta.Content.Headers.ContentType?.MediaType);
        var contenido = await respuesta.Content.ReadAsByteArrayAsync();
        var hash = Convert.ToHexStringLower(SHA256.HashData(contenido));
        Assert.Equal(hash, Assert.Single(respuesta.Headers.GetValues("X-Hash-Sha256")));
        var codigo = Assert.Single(respuesta.Headers.GetValues("X-Codigo-Verificacion"));

        var constancia = await cliente.GetFromJsonAsync<ExportacionDto>(Ruta($"/api/v1/reportes/exportaciones/{codigo}"));

        Assert.Equal(hash, constancia!.HashSha256);
        Assert.Equal("XLSX", constancia.Formato);
        Assert.StartsWith("VER-", codigo, StringComparison.Ordinal);
        var anterior = await cliente.GetFromJsonAsync<ExportacionDto>(Ruta($"/api/v1/reportes/exportaciones/{constancia.CodigoVerificacion}"));
        Assert.Equal(hash, anterior!.HashSha256);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Ruta("/api/v1/reportes/exportaciones/no-es-un-codigo"))).StatusCode);
        Assert.Equal(_donante, constancia.DonanteId);
        Assert.Equal(contenido.LongLength, constancia.TamanioBytes);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_ElCodigoNoExiste()
    {
        using var cliente = Cliente("reportes:leer_impacto_donante");

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Ruta($"/api/v1/reportes/exportaciones/{Guid.NewGuid()}"))).StatusCode);
    }

    [Fact]
    public async Task Debe_RechazarCambios_Cuando_SeIntentaAlterarUnaConstancia()
    {
        var exportacion = ExportacionReporteImpacto.Registrar(
            Guid.NewGuid(), Guid.NewGuid(), _donante, null, null, FormatoExportacion.Pdf, DateTimeOffset.UtcNow, new string('c', 64), 10, 0, false, DateTimeOffset.UtcNow);
        await using var dbContext = _fixture.CrearDbContext();
        await new ExportacionReporteRepository(dbContext).AgregarAsync(exportacion);
        await dbContext.SaveChangesAsync();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE audit.exportacion_reporte_impacto SET numero_becarios = 99 WHERE id = {exportacion.Id}"));

        Assert.Contains("inmutable", excepcion.MessageText, StringComparison.Ordinal);
    }

    private static Uri Ruta(string ruta) => new(ruta, UriKind.Relative);

    private HttpClient Cliente(string permisos)
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraUsuario, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraRoles, "COORDINADOR_PROGRAMA");
        cliente.DefaultRequestHeaders.Add(AutenticacionDePrueba.CabeceraPermisos, permisos);
        return cliente;
    }
}
