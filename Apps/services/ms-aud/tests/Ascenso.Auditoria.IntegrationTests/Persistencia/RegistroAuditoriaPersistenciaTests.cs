using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica HU-35A contra un PostgreSQL real: encadenamiento, inmutabilidad
/// a nivel de motor, idempotencia y concurrencia de la cadena.
/// </summary>
public sealed class RegistroAuditoriaPersistenciaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private readonly PostgreSqlAuditoriaFixture _fixture;

    public RegistroAuditoriaPersistenciaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_PersistirYEncadenarLosRegistros_Cuando_SeRegistranDosDecisiones()
    {
        var primera = await RegistrarAsync(CrearComando());
        var segunda = await RegistrarAsync(CrearComando());

        await using var dbContext = _fixture.CrearDbContext();
        var registros = await dbContext.RegistrosAuditoria
            .Where(r => r.Secuencia == primera.Secuencia || r.Secuencia == segunda.Secuencia)
            .OrderBy(r => r.Secuencia)
            .ToListAsync();

        Assert.Equal(2, registros.Count);
        Assert.Equal(registros[0].Secuencia + 1, registros[1].Secuencia);
        Assert.Equal(registros[0].HashRegistro, registros[1].HashAnterior);
        Assert.All(registros, registro => Assert.True(registro.TieneHashIntegro()));
    }

    [Fact]
    public async Task Debe_ConservarElHashIntegro_Cuando_LaFechaTienePrecisionDeTicks()
    {
        var comando = CrearComando() with { FechaHoraExacta = DateTimeOffset.UtcNow.AddTicks(7) };

        var respuesta = await RegistrarAsync(comando);

        await using var dbContext = _fixture.CrearDbContext();
        var registro = await dbContext.RegistrosAuditoria.SingleAsync(r => r.Secuencia == respuesta.Secuencia);
        Assert.True(registro.TieneHashIntegro());
    }

    [Theory]
    [InlineData("UPDATE audit.registro_auditoria SET motivo_justificado = 'Justificación alterada'")]
    [InlineData("DELETE FROM audit.registro_auditoria")]
    [InlineData("TRUNCATE audit.registro_auditoria")]
    public async Task Debe_RechazarLaModificacionDirecta_Cuando_SeIntentaEditarOBorrarLaBitacora(string sql)
    {
        await RegistrarAsync(CrearComando());

        await using var dbContext = _fixture.CrearDbContext();
        var excepcion = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync(sql));

        Assert.Contains("inmutable", excepcion.MessageText, StringComparison.Ordinal);
        Assert.True(await dbContext.RegistrosAuditoria.AnyAsync());
    }

    [Fact]
    public async Task Debe_RegistrarUnaSolaVez_Cuando_ElMismoEventoLlegaDosVeces()
    {
        var comando = CrearComando();

        var primera = await RegistrarAsync(comando);
        var segunda = await RegistrarAsync(comando);

        await using var dbContext = _fixture.CrearDbContext();
        Assert.False(primera.EsDuplicado);
        Assert.True(segunda.EsDuplicado);
        Assert.Equal(1, await dbContext.RegistrosAuditoria.CountAsync(r => r.EventoOrigenId == comando.EventoOrigenId));
    }

    [Fact]
    public async Task Debe_MantenerLaCadenaSinBifurcaciones_Cuando_LleganDecisionesSimultaneas()
    {
        const int decisiones = 10;

        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, decisiones).Select(_ => RegistrarAsync(CrearComando())));

        var secuencias = respuestas.Select(r => r.Secuencia!.Value).Order().ToList();
        Assert.Equal(decisiones, secuencias.Distinct().Count());
        Assert.Equal(decisiones, secuencias[^1] - secuencias[0] + 1);

        await using var dbContext = _fixture.CrearDbContext();
        var cadena = await dbContext.RegistrosAuditoria.OrderBy(r => r.Secuencia).ToListAsync();
        var hashEsperado = CalculadoraHashAuditoria.HashGenesis;
        foreach (var registro in cadena)
        {
            Assert.Equal(hashEsperado, registro.HashAnterior);
            Assert.True(registro.TieneHashIntegro());
            hashEsperado = registro.HashRegistro;
        }
    }

    private async Task<RegistrarDecisionAuditadaResponse> RegistrarAsync(RegistrarDecisionAuditadaCommand comando)
    {
        // Cada registro usa su propio contexto, como cada mensaje recibido en producción.
        await using var dbContext = _fixture.CrearDbContext();
        var handler = new RegistrarDecisionAuditadaCommandHandler(
            new RegistroAuditoriaRepository(dbContext),
            new UnitOfWork(dbContext),
            TimeProvider.System);

        return await handler.HandleAsync(comando);
    }

    private static RegistrarDecisionAuditadaCommand CrearComando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            new DateTimeOffset(2026, 12, 2, 9, 30, 0, TimeSpan.FromHours(-4)),
            Guid.NewGuid(),
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            TipoAccionAuditoria.Suspension,
            "Beca",
            Guid.NewGuid(),
            "ACTIVA",
            "SUSPENDIDA",
            "Licencia médica aprobada por la universidad.",
            BecaId: Guid.NewGuid());
}
