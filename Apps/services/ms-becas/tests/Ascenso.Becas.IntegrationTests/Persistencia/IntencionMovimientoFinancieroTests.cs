using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class IntencionMovimientoFinancieroTests
{
    private readonly PostgreSqlFixture _fixture;

    public IntencionMovimientoFinancieroTests(PostgreSqlFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task ConservaIntencionSinOtpTrasRollbackLocalYNoLaBorraSiFallaElCommit()
    {
        var becaId = Guid.CreateVersion7();
        var clave = $"suspension-{becaId:N}-0";
        var movimiento = new MovimientoPresupuestoPrograma(Guid.CreateVersion7(),
            becaId, Guid.CreateVersion7(), becaId,
            TipoMovimientoPresupuestoPrograma.Suspension, 100m, clave);
        var comando = new SuspenderBecaCommand(becaId, TipoSuspensionBeca.Manual,
            "Revisión administrativa", "Entregar soporte académico",
            new DateOnly(2026, 12, 4), new DateOnly(2027, 1, 4), false,
            "Justificación suficiente");
        var intencion = new IntencionMovimientoFinanciero(movimiento,
            comando, null, DatosPrueba.CrearContextoOperacion());

        await using (var fallida = _fixture.CrearContexto())
        {
            await using var transaccion = await fallida.Database.BeginTransactionAsync();
            await new IntencionMovimientoFinancieroStore(fallida).GuardarAsync(intencion);
            await transaccion.RollbackAsync();
        }

        await using var recuperacion = _fixture.CrearContexto();
        var store = new IntencionMovimientoFinancieroStore(recuperacion);
        var guardada = await store.ObtenerAsync(clave);
        Assert.NotNull(guardada);
        Assert.Equal(comando, guardada.Suspension);
        Assert.Equal(movimiento, guardada.Movimiento);
        Assert.Equal(intencion.Contexto.UsuarioAutorId, guardada.Contexto.UsuarioAutorId);
        Assert.Equal(intencion.Contexto.CorrelacionId, guardada.Contexto.CorrelacionId);
        Assert.Equal(intencion.Contexto.Fecha, guardada.Contexto.Fecha);
        Assert.Null(guardada.Reanudacion);
        Assert.Contains(clave, await store.ListarPendientesAsync(100));

        await using (var transaccion = await recuperacion.Database.BeginTransactionAsync())
        {
            await store.EliminarEnTransaccionAsync(clave);
            await transaccion.RollbackAsync();
        }
        Assert.NotNull(await store.ObtenerAsync(clave));

        await using (var transaccion = await recuperacion.Database.BeginTransactionAsync())
        {
            await store.EliminarEnTransaccionAsync(clave);
            await transaccion.CommitAsync();
        }
        Assert.Null(await store.ObtenerAsync(clave));
    }
}
