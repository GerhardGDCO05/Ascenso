using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Reportes.Financiero;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Ascenso.Auditoria.IntegrationTests.Api;

public sealed class ReporteFinancieroTests
{
    [Fact]
    public async Task ProyectaSinRetrocederYExportaSoloDentroDelAlcanceConSegundoFactor()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync();
        await using var fabrica = new FabricaApiAuditoria(_ => { }, new Dictionary<string, string>
        {
            ["ConnectionStrings:Auditoria"] = postgres.GetConnectionString(),
            ["Persistencia:MigrarAlIniciar"] = "true"
        });
        using var cliente = fabrica.CreateClient();
        var programa = Guid.NewGuid();
        var autor = Guid.NewGuid();
        var ruta = $"/api/v1/reportes/programas/{programa}/financiero";
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(ruta)).StatusCode);
        cliente.DefaultRequestHeaders.Add("X-Usuario", autor.ToString());
        cliente.DefaultRequestHeaders.Add("X-Roles", "COORDINADOR_PROGRAMA");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        cliente.DefaultRequestHeaders.Add("X-Permisos", "programas:leer");
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(ruta)).StatusCode);
        cliente.DefaultRequestHeaders.Add("X-Amr", "totp");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta + "/exportacion")).StatusCode);
        cliente.DefaultRequestHeaders.Add("X-Programas", programa.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(ruta)).StatusCode);
        var corte = new CorteFinanciero(Guid.NewGuid(), programa, 4, DateTimeOffset.UnixEpoch,
            "2026-2", "USD", "LIBERACION_RESERVA", "OFERTA_RECHAZADA", 20,
            100, 10, 15, 30, 20, 5, 20, 1, 2, 1, 1, 10, 2, 1, 2);
        async Task Enviar(CorteFinanciero evento)
        {
            await using var scope = fabrica.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ReporteFinancieroHandler>().ProyectarAsync(evento, CancellationToken.None);
        }

        var anterior = corte with { EventoId = Guid.NewGuid(), Version = 3, TipoOperacion = "REVOCACION", TipoCierre = "REVOCACION_DEFINITIVA", Monto = 40 };
        await Enviar(corte);
        await Task.WhenAll(Enviar(anterior), Enviar(anterior));
        await Enviar(anterior with { EventoId = Guid.NewGuid(), Version = 2, PeriodoAcademicoId = "2026-1" });
        await Assert.ThrowsAsync<DbUpdateException>(() => Enviar(anterior with { Monto = 999 }));
        var resultado = await cliente.GetFromJsonAsync<ReporteFinancieroPrograma>(ruta);
        Assert.Equal(corte, resultado!.Corte);
        Assert.Equal(40, resultado.LiberadoRevocadas);
        var archivo = await cliente.GetByteArrayAsync(ruta + "/exportacion");
        using var libro = new XLWorkbook(new MemoryStream(archivo));
        Assert.Equal(70, libro.Worksheet(1).Cell("B9").GetValue<decimal>());
        Assert.Equal(20, libro.Worksheet(1).Cell("B14").GetValue<decimal>());
        Assert.Equal(40, libro.Worksheet(1).Cell("B15").GetValue<decimal>());
        await using var consulta = fabrica.Services.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<AuditoriaDbContext>();
        Assert.Equal(3, await db.Set<CorteFinanciero>().CountAsync());
        var registro = await db.Set<ExportacionFinanciera>().SingleAsync();
        Assert.Equal(autor, registro.GeneradoPorUsuarioId);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(archivo)), registro.HashArchivoSha256);
    }
}
