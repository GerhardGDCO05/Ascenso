using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class CalendarioAcademicoPostgreSqlTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("11111111-aaaa-7000-8000-000000003801");

    private readonly PostgreSqlFixture _fixture;

    public CalendarioAcademicoPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PersistirYListar_ConSolapamientoDeFechas_OrdenaPorOrdenSecuencia()
    {
        await LimpiarPeriodosAsync();

        var p1 = PeriodoAcademico.Crear(
            UuidV7.Nuevo(_instanteBaseUtc),
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            _instanteBaseUtc,
            _actorId);
        var p2 = PeriodoAcademico.Crear(
            UuidV7.Nuevo(_instanteBaseUtc.AddSeconds(1)),
            "2026-2",
            "Segundo Semestre 2026",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15),
            _instanteBaseUtc,
            _actorId);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctx);
            await repo.AgregarAsync(p2);
            await repo.AgregarAsync(p1);
            await ctx.GuardarCambiosAsync();
        }

        await using (var ctxLectura = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctxLectura);
            var todos = await repo.ListarAsync();

            todos.Select(p => p.Codigo).Should().Equal("2026-1", "2026-2");
            todos.Select(p => p.Estado).Should().Equal(EstadoPeriodo.Programado, EstadoPeriodo.Programado);
        }
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConCodigoDuplicado_TraduceACodigoPeriodoDuplicadoException()
    {
        await LimpiarPeriodosAsync();

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctx);
            await repo.AgregarAsync(PeriodoAcademico.Crear(
                UuidV7.Nuevo(_instanteBaseUtc),
                "2026-1",
                "Original",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _instanteBaseUtc,
                _actorId));
            await ctx.GuardarCambiosAsync();
        }

        await using (var ctxDuplicado = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctxDuplicado);
            await repo.AgregarAsync(PeriodoAcademico.Crear(
                UuidV7.Nuevo(_instanteBaseUtc.AddSeconds(1)),
                "2026-1",
                "Duplicado",
                2,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 12, 15),
                _instanteBaseUtc,
                _actorId));

            var accion = () => ctxDuplicado.GuardarCambiosAsync();
            await accion.Should().ThrowAsync<CodigoPeriodoDuplicadoException>();
        }
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConOrdenSecuenciaDuplicado_TraduceAOrdenSecuenciaPeriodoDuplicadoException()
    {
        await LimpiarPeriodosAsync();

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctx);
            await repo.AgregarAsync(PeriodoAcademico.Crear(
                UuidV7.Nuevo(_instanteBaseUtc),
                "2026-1",
                "Original",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _instanteBaseUtc,
                _actorId));
            await ctx.GuardarCambiosAsync();
        }

        await using (var ctxDuplicado = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctxDuplicado);
            await repo.AgregarAsync(PeriodoAcademico.Crear(
                UuidV7.Nuevo(_instanteBaseUtc.AddSeconds(1)),
                "2026-2",
                "Duplicado en secuencia",
                1,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 12, 15),
                _instanteBaseUtc,
                _actorId));

            var accion = () => ctxDuplicado.GuardarCambiosAsync();
            await accion.Should().ThrowAsync<OrdenSecuenciaPeriodoDuplicadoException>();
        }
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConDosPeriodosActuales_TraduceAPeriodoActualDuplicadoException()
    {
        await LimpiarPeriodosAsync();

        var p1 = PeriodoAcademico.Crear(
            UuidV7.Nuevo(_instanteBaseUtc),
            "2026-1",
            "Primero",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            _instanteBaseUtc,
            _actorId);
        p1.MarcarComoVigente(_instanteBaseUtc.AddMinutes(1), _actorId);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctx);
            await repo.AgregarAsync(p1);
            await ctx.GuardarCambiosAsync();
        }

        var p2 = PeriodoAcademico.Crear(
            UuidV7.Nuevo(_instanteBaseUtc.AddSeconds(1)),
            "2026-2",
            "Segundo",
            2,
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 12, 15),
            _instanteBaseUtc,
            _actorId);
        p2.MarcarComoVigente(_instanteBaseUtc.AddMinutes(2), _actorId);

        await using (var ctxSegundo = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctxSegundo);
            await repo.AgregarAsync(p2);

            var accion = () => ctxSegundo.GuardarCambiosAsync();
            await accion.Should().ThrowAsync<PeriodoActualDuplicadoException>();
        }
    }

    [Fact]
    public async Task GuardarCambiosAsync_EdicionConcurrenteOptimista_LanzaExcepcionConflictoConcurrencia()
    {
        await LimpiarPeriodosAsync();

        var periodoId = UuidV7.Nuevo(_instanteBaseUtc);
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new PeriodoAcademicoRepository(ctx);
            await repo.AgregarAsync(PeriodoAcademico.Crear(
                periodoId,
                "2026-1",
                "Original",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _instanteBaseUtc,
                _actorId));
            await ctx.GuardarCambiosAsync();
        }

        await using var ctxA = _fixture.CrearContexto();
        await using var ctxB = _fixture.CrearContexto();

        var pA = await new PeriodoAcademicoRepository(ctxA).ObtenerPorIdAsync(periodoId);
        var pB = await new PeriodoAcademicoRepository(ctxB).ObtenerPorIdAsync(periodoId);

        pA!.Actualizar(
            "2026-1",
            "Edición A",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 20),
            null,
            _instanteBaseUtc.AddMinutes(5),
            _actorId);
        await ctxA.GuardarCambiosAsync();

        pB!.Actualizar(
            "2026-1",
            "Edición B",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 25),
            null,
            _instanteBaseUtc.AddMinutes(6),
            _actorId);

        var accion = () => ctxB.GuardarCambiosAsync();
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
    }

    private async Task LimpiarPeriodosAsync()
    {
        await using var ctx = _fixture.CrearContexto();
        await ctx.Database.ExecuteSqlRawAsync("DELETE FROM plataforma.periodos_academicos;");
    }
}
