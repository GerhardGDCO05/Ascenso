using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica contra PostgreSQL real el historial del becario (RF-28): idempotencia,
/// orden descendente por fecha e inmutabilidad en el motor.
/// </summary>
public sealed class HistorialBecarioPersistenciaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;

    public HistorialBecarioPersistenciaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_DevolverLaLineaDeTiempoDescendente_Cuando_ElBecarioTieneVariosHechos()
    {
        var becario = Guid.NewGuid();
        await RegistrarAsync(CrearComando(becario, "OTORGADA", _base));
        await RegistrarAsync(CrearComando(becario, "SUSPENDIDA", _base.AddMonths(3)));
        await RegistrarAsync(CrearComando(becario, "ACTIVA", _base.AddMonths(1)));
        await RegistrarAsync(CrearComando(Guid.NewGuid(), "ACTIVA", _base.AddMonths(2)));

        await using var dbContext = _fixture.CrearDbContext();
        var pagina = await new HistorialBecarioLectura(dbContext).ObtenerPorPostulanteAsync(becario, null, 1, 50);

        Assert.Equal(3, pagina.TotalElementos);
        Assert.Equal(["SUSPENDIDA", "ACTIVA", "OTORGADA"], pagina.Elementos.Select(h => h.EstadoNuevo));
    }

    [Fact]
    public async Task Debe_GuardarUnaSolaFila_Cuando_ElMismoEventoLlegaDosVeces()
    {
        var comando = CrearComando(Guid.NewGuid(), "ACTIVA", _base);

        Assert.True(await RegistrarAsync(comando));
        Assert.False(await RegistrarAsync(comando));

        await using var dbContext = _fixture.CrearDbContext();
        Assert.Equal(1, await dbContext.EventosHistorialBecario.CountAsync(e => e.EventoOrigenId == comando.EventoOrigenId));
    }

    [Fact]
    public async Task Debe_RechazarUpdateYDelete_Cuando_SeIntentaAlterarUnHecho()
    {
        var comando = CrearComando(Guid.NewGuid(), "REVOCADA", _base);
        await RegistrarAsync(comando);

        await using var dbContext = _fixture.CrearDbContext();
        var actualizar = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlAsync(
            $"UPDATE audit.evento_historial_becario SET estado_nuevo = 'ACTIVA' WHERE evento_origen_id = {comando.EventoOrigenId}"));
        var borrar = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlAsync(
            $"DELETE FROM audit.evento_historial_becario WHERE evento_origen_id = {comando.EventoOrigenId}"));

        Assert.Contains("inmutable", actualizar.MessageText, StringComparison.Ordinal);
        Assert.Contains("inmutable", borrar.MessageText, StringComparison.Ordinal);
    }

    private async Task<bool> RegistrarAsync(RegistrarHechoHistorialCommand comando)
    {
        await using var dbContext = _fixture.CrearDbContext();
        var handler = new RegistrarHechoHistorialCommandHandler(
            new EventoHistorialBecarioRepository(dbContext),
            new UnitOfWork(dbContext),
            TimeProvider.System);

        return await handler.HandleAsync(comando);
    }

    private static RegistrarHechoHistorialCommand CrearComando(Guid postulanteId, string estadoNuevo, DateTimeOffset fecha)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            fecha,
            Guid.NewGuid(),
            postulanteId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BECA",
            Guid.NewGuid(),
            null,
            estadoNuevo,
            Guid.NewGuid(),
            "CAMBIO_DE_ESTADO",
            false,
            null,
            false);
}
