using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica contra PostgreSQL la vista de la Fundación (HU-28B): último estado por beca,
/// alerta de doble beneficio, búsqueda por programa y constancia inmutable de la consulta.
/// </summary>
public sealed class HistorialIntegralLecturaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private static readonly DateTimeOffset _base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlAuditoriaFixture _fixture;

    public HistorialIntegralLecturaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_MostrarLaFichaConAlertaYRegistrarLaConsulta_Cuando_HayDosBecasActivasEnElMismoPeriodo()
    {
        var persona = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var becaA = Guid.NewGuid();
        var becaB = Guid.NewGuid();
        await RegistrarAsync(Hecho(persona, becaA, Guid.NewGuid(), periodo, "OTORGADA", _base));
        await RegistrarAsync(Hecho(persona, becaA, Guid.NewGuid(), periodo, "ACTIVA", _base.AddDays(5)));
        await RegistrarAsync(Hecho(persona, becaB, Guid.NewGuid(), periodo, "ACTIVA", _base.AddDays(7)));
        var consultor = Guid.NewGuid();

        FichaHistorialDto ficha;
        await using (var dbContext = _fixture.CrearDbContext())
        {
            var handler = new ObtenerHistorialIntegralQueryHandler(
                new HistorialBecarioLectura(dbContext),
                new RegistroAccesoConsultaRepository(dbContext),
                new UnitOfWork(dbContext),
                TimeProvider.System);
            ficha = await handler.HandleAsync(new ObtenerHistorialIntegralQuery(persona, consultor, ["DIRECCION"]));
        }

        Assert.Equal(2, ficha.Becas.Count);
        Assert.All(ficha.Becas, beca => Assert.Equal("ACTIVA", beca.EstadoActual));
        Assert.True(ficha.TieneConflictoDobleBeneficio);
        Assert.Equal(3, ficha.Hechos.TotalElementos);

        await using var verificacion = _fixture.CrearDbContext();
        var acceso = await verificacion.RegistrosAccesoConsulta.SingleAsync(r => r.UsuarioAutorId == consultor);
        Assert.Equal(persona, acceso.PostulanteConsultadoId);
        Assert.Equal("DIRECCION", acceso.RolesConsultor);
    }

    [Fact]
    public async Task Debe_DevolverElUltimoEstadoDeCadaBeca_Cuando_SeBuscaPorPrograma()
    {
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await RegistrarAsync(Hecho(Guid.NewGuid(), beca, programa, periodo, "ACTIVA", _base));
        await RegistrarAsync(Hecho(Guid.NewGuid(), beca, programa, periodo, "SUSPENDIDA", _base.AddMonths(1)));
        await RegistrarAsync(Hecho(Guid.NewGuid(), Guid.NewGuid(), programa, periodo, "ACTIVA", _base));
        await RegistrarAsync(Hecho(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), periodo, "ACTIVA", _base));

        await using var dbContext = _fixture.CrearDbContext();
        var pagina = await new HistorialBecarioLectura(dbContext).BuscarBecasAsync(programa, null, 1, 20);

        Assert.Equal(2, pagina.TotalElementos);
        Assert.Equal("SUSPENDIDA", pagina.Elementos.Single(b => b.BecaId == beca).EstadoActual);
    }

    [Fact]
    public async Task Debe_RechazarCambiosEnLaConstancia_Cuando_SeIntentaBorrarUnaConsulta()
    {
        await using var dbContext = _fixture.CrearDbContext();

        var borrar = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("DELETE FROM audit.registro_acceso_consulta"));
        var truncar = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("TRUNCATE audit.registro_acceso_consulta"));

        Assert.Contains("inmutable", borrar.MessageText, StringComparison.Ordinal);
        Assert.Contains("inmutable", truncar.MessageText, StringComparison.Ordinal);
    }

    private async Task RegistrarAsync(RegistrarHechoHistorialCommand comando)
    {
        await using var dbContext = _fixture.CrearDbContext();
        await new RegistrarHechoHistorialCommandHandler(
            new EventoHistorialBecarioRepository(dbContext),
            new UnitOfWork(dbContext),
            TimeProvider.System).HandleAsync(comando);
    }

    private static RegistrarHechoHistorialCommand Hecho(
        Guid persona, Guid beca, Guid programa, Guid periodo, string estado, DateTimeOffset fecha)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            fecha,
            Guid.NewGuid(),
            persona,
            Guid.NewGuid(),
            beca,
            programa,
            periodo,
            "BECA",
            beca,
            null,
            estado,
            Guid.NewGuid(),
            "CAMBIO_DE_ESTADO",
            false,
            null,
            false);
}
