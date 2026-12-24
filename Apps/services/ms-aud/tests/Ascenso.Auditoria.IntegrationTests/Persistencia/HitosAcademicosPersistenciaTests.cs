using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica contra PostgreSQL que los hitos de seguimiento académico de MS-BEC quedan en la
/// línea de tiempo del becario y que un llamado de atención no cambia el estado vigente.
/// </summary>
public sealed class HitosAcademicosPersistenciaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;

    public HitosAcademicosPersistenciaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_MostrarElSeguimientoSinCambiarElEstado_Cuando_LaConsecuenciaEsUnLlamadoDeAtencion()
    {
        var becario = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var reporte = Guid.NewGuid();
        var evaluacion = Guid.NewGuid();
        var periodoReporte = Guid.NewGuid();
        await RegistrarHechoBecaAsync(becario, beca, "OTORGADA", "ACTIVA", _base);
        await RegistrarHitoAsync(new RegistrarHitoAcademicoCommand(
            Guid.NewGuid(), Guid.NewGuid(), _base.AddMonths(4), beca,
            HitosSeguimientoAcademico.TipoEntidadReporte, reporte, null,
            HitosSeguimientoAcademico.EstadoEntregado, HitosSeguimientoAcademico.MotivoEntregaEnPlazo, periodoReporte));
        await RegistrarHitoAsync(new RegistrarHitoAcademicoCommand(
            Guid.NewGuid(), Guid.NewGuid(), _base.AddMonths(4).AddDays(5), beca,
            HitosSeguimientoAcademico.TipoEntidadEvaluacion, evaluacion, null,
            HitosSeguimientoAcademico.EstadoNoCumpleCondiciones, HitosSeguimientoAcademico.MotivoEvaluacion("LLAMADO_ATENCION")));
        await RegistrarHitoAsync(new RegistrarHitoAcademicoCommand(
            Guid.NewGuid(), Guid.NewGuid(), _base.AddMonths(4).AddDays(6), beca,
            HitosSeguimientoAcademico.TipoEntidadEvaluacion, evaluacion, HitosSeguimientoAcademico.EstadoNoCumpleCondiciones,
            HitosSeguimientoAcademico.EstadoConsecuenciaAplicada, HitosSeguimientoAcademico.MotivoConsecuencia("LLAMADO_ATENCION")));

        await using var dbContext = _fixture.CrearDbContext();
        var lectura = new HistorialBecarioLectura(dbContext);
        var linea = await lectura.ObtenerPorPostulanteAsync(becario, null, 1, 50);
        var estados = await lectura.ObtenerEstadosBecasAsync(becario);

        Assert.Equal(4, linea.TotalElementos);
        var entrega = Assert.Single(linea.Elementos, h => h.TipoEntidad == HitosSeguimientoAcademico.TipoEntidadReporte);
        Assert.Equal(reporte, entrega.EntidadReferenciaId);
        Assert.Equal(periodoReporte, entrega.PeriodoAcademicoId);
        Assert.Equal(
            [HitosSeguimientoAcademico.EstadoConsecuenciaAplicada, HitosSeguimientoAcademico.EstadoNoCumpleCondiciones],
            linea.Elementos.Where(h => h.TipoEntidad == HitosSeguimientoAcademico.TipoEntidadEvaluacion).Select(h => h.EstadoNuevo));
        Assert.Equal("ACTIVA", Assert.Single(estados).EstadoActual);
    }

    private async Task RegistrarHechoBecaAsync(Guid becario, Guid beca, string? anterior, string nuevo, DateTimeOffset fecha)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await Registrador(dbContext).HandleAsync(new RegistrarHechoHistorialCommand(
            Guid.NewGuid(), Guid.NewGuid(), fecha, Guid.NewGuid(), becario, beca, beca, Guid.NewGuid(), Guid.NewGuid(),
            "BECA", beca, anterior, nuevo, Guid.NewGuid(), "CAMBIO_DE_ESTADO", false, null, false));
    }

    private async Task RegistrarHitoAsync(RegistrarHitoAcademicoCommand comando)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await new RegistrarHitoAcademicoCommandHandler(new ContextoBecaHistorialLectura(dbContext), Registrador(dbContext))
            .HandleAsync(comando);
    }

    private static RegistrarHechoHistorialCommandHandler Registrador(AuditoriaDbContext dbContext)
        => new(new EventoHistorialBecarioRepository(dbContext), new UnitOfWork(dbContext), TimeProvider.System);
}
