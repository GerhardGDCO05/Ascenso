using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica contra PostgreSQL que los hitos de pausa de MS-BEC (RF-27) se ubican en la
/// línea de tiempo del becario correcto y no alteran el estado vigente de la beca.
/// </summary>
public sealed class HitosPausaPersistenciaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;

    public HitosPausaPersistenciaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_UbicarLaPausaEnLaLineaDeTiempoDelBecario_Cuando_LaBecaYaTieneHechos()
    {
        var becario = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var pausa = Guid.NewGuid();
        await RegistrarHechoBecaAsync(becario, beca, "OTORGADA", "ACTIVA", _base);
        await RegistrarHitoAsync(beca, pausa, null, HitosPausaBeca.EstadoSolicitada, HitosPausaBeca.MotivoSolicitud("PAUSA"), _base.AddMonths(2));
        await RegistrarHitoAsync(beca, pausa, null, HitosPausaBeca.EstadoAprobadaActiva, HitosPausaBeca.MotivoAprobacion, _base.AddMonths(2).AddDays(3));
        await RegistrarHechoBecaAsync(becario, beca, "ACTIVA", "SUSPENDIDA", _base.AddMonths(2).AddDays(3));

        await using var dbContext = _fixture.CrearDbContext();
        var lectura = new HistorialBecarioLectura(dbContext);
        var linea = await lectura.ObtenerPorPostulanteAsync(becario, null, 1, 50);
        var estados = await lectura.ObtenerEstadosBecasAsync(becario);

        Assert.Equal(4, linea.TotalElementos);
        var pausas = linea.Elementos.Where(h => h.TipoEntidad == HitosPausaBeca.TipoEntidad).ToList();
        Assert.Equal([HitosPausaBeca.EstadoAprobadaActiva, HitosPausaBeca.EstadoSolicitada], pausas.Select(h => h.EstadoNuevo));
        Assert.All(pausas, h => Assert.Equal(pausa, h.EntidadReferenciaId));
        Assert.Equal("SUSPENDIDA", Assert.Single(estados).EstadoActual);
    }

    [Fact]
    public async Task Debe_TomarLasClavesDelUltimoHecho_Cuando_LaBecaTieneVariosHechos()
    {
        var becario = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await RegistrarHechoBecaAsync(becario, beca, null, "OTORGADA", _base);
        var periodoVigente = await RegistrarHechoBecaAsync(becario, beca, "OTORGADA", "ACTIVA", _base.AddDays(10));

        await using var dbContext = _fixture.CrearDbContext();
        var contexto = await new ContextoBecaHistorialLectura(dbContext).ObtenerAsync(beca);

        Assert.NotNull(contexto);
        Assert.Equal(becario, contexto.PostulanteEstudianteId);
        Assert.Equal(periodoVigente, contexto.PeriodoAcademicoId);
        Assert.Null(await new ContextoBecaHistorialLectura(dbContext).ObtenerAsync(Guid.NewGuid()));
    }

    private async Task<Guid> RegistrarHechoBecaAsync(Guid becario, Guid beca, string? anterior, string nuevo, DateTimeOffset fecha)
    {
        var periodo = Guid.NewGuid();
        await using var dbContext = _fixture.CrearDbContext();
        await Registrador(dbContext).HandleAsync(new RegistrarHechoHistorialCommand(
            Guid.NewGuid(), Guid.NewGuid(), fecha, Guid.NewGuid(), becario, beca, beca, Guid.NewGuid(), periodo,
            "BECA", beca, anterior, nuevo, Guid.NewGuid(), "CAMBIO_DE_ESTADO", false, null, false));
        return periodo;
    }

    private async Task RegistrarHitoAsync(Guid beca, Guid pausa, string? anterior, string nuevo, string motivo, DateTimeOffset fecha)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await new RegistrarHitoPausaCommandHandler(new ContextoBecaHistorialLectura(dbContext), Registrador(dbContext))
            .HandleAsync(new RegistrarHitoPausaCommand(Guid.NewGuid(), Guid.NewGuid(), fecha, beca, pausa, anterior, nuevo, motivo));
    }

    private static RegistrarHechoHistorialCommandHandler Registrador(AuditoriaDbContext dbContext)
        => new(new EventoHistorialBecarioRepository(dbContext), new UnitOfWork(dbContext), TimeProvider.System);
}
