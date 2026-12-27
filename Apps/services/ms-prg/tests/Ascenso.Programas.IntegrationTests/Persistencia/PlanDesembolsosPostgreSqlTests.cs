using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class PlanDesembolsosPostgreSqlTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000991");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000992");
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var contexto = CrearContexto();
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
        => await _postgres.DisposeAsync();

    [Fact]
    public async Task Debe_PersistirYActualizarInPlacePlanDesembolsos_YConsultarOrdenado_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaActivo("BECA-PLAN-PG-01", fechaBase);
        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000993");

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        // 1. Configuración inicial MENSUAL / BECARIO con 3 cuotas
        await using (var ctxCrear = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxCrear, new RelojFijo(fechaBase));
            var configurado = await handler.HandleAsync(new ConfigurarPlanDesembolsosCommand(
                programa.Id,
                periodoId,
                "MENSUAL",
                "BECARIO",
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 6, 30),
                true,
                [
                    new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 1), 100.00m),
                    new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 3, 1), 100.00m),
                    new CuotaPlanDesembolsoInternoDto(3, new DateOnly(2027, 4, 1), 100.00m)
                ],
                _usuarioId));

            configurado.Frecuencia.Should().Be("MENSUAL");
            configurado.Destinatario.Should().Be("BECARIO");
            configurado.Cuotas.Should().HaveCount(3);
        }

        // 2. Consulta interna real -> 200 con MENSUAL / BECARIO y 3 cuotas ordenadas 1..3
        await using (var ctxLeer1 = CrearContexto())
        {
            var queryHandler = CrearQueryHandler(ctxLeer1);
            var dto = await queryHandler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoId));

            dto.ProgramaBecaId.Should().Be(programa.Id);
            dto.PeriodoAcademicoId.Should().Be(periodoId);
            dto.Frecuencia.Should().Be("MENSUAL");
            dto.Destinatario.Should().Be("BECARIO");
            dto.FechaInicio.Should().Be(new DateOnly(2027, 1, 1));
            dto.FechaFin.Should().Be(new DateOnly(2027, 6, 30));
            dto.Cuotas.Select(c => c.NumeroCuota).Should().Equal(1, 2, 3);
            dto.Cuotas.Select(c => c.Monto).Should().Equal(100.00m, 100.00m, 100.00m);
        }

        // 3. Actualización in-place a SEMESTRAL / INSTITUCION con 2 cuotas (sin colisión de índice único)
        await using (var ctxActualizar = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxActualizar, new RelojFijo(fechaBase.AddMinutes(5)));
            var actualizado = await handler.HandleAsync(new ConfigurarPlanDesembolsosCommand(
                programa.Id,
                periodoId,
                "SEMESTRAL",
                "INSTITUCION",
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 6, 30),
                true,
                [
                    new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 15), 250.50m),
                    new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 5, 15), 250.50m)
                ],
                _usuarioId));

            actualizado.Frecuencia.Should().Be("SEMESTRAL");
            actualizado.Destinatario.Should().Be("INSTITUCION");
            actualizado.Cuotas.Should().HaveCount(2);
        }

        // 4. Consulta interna real -> 200 con SEMESTRAL / INSTITUCION y exactamente 2 cuotas
        await using (var ctxLeer2 = CrearContexto())
        {
            var queryHandler = CrearQueryHandler(ctxLeer2);
            var dto = await queryHandler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoId));

            dto.Frecuencia.Should().Be("SEMESTRAL");
            dto.Destinatario.Should().Be("INSTITUCION");
            dto.Cuotas.Should().HaveCount(2);
            dto.Cuotas[0].Should().Be(new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 15), 250.50m));
            dto.Cuotas[1].Should().Be(new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 5, 15), 250.50m));

            var totalCuotasBd = await ctxLeer2.CuotasPlanDesembolso
                .CountAsync(c => c.PlanDesembolsoProgramaId != Guid.Empty);
            totalCuotasBd.Should().Be(2);
        }
    }

    [Fact]
    public async Task Debe_Responder404EnPlanInactivo_PeriodoSinPlan_YProgramaInexistente_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaActivo("BECA-PLAN-PG-02", fechaBase);
        var periodoInactivoId = Guid.Parse("01966000-0000-7000-8000-000000000994");
        var periodoSinPlanId = Guid.Parse("01966000-0000-7000-8000-000000000995");

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        await using (var ctxPlanInactivo = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxPlanInactivo, new RelojFijo(fechaBase));
            await handler.HandleAsync(new ConfigurarPlanDesembolsosCommand(
                programa.Id,
                periodoInactivoId,
                "MENSUAL",
                "BECARIO",
                new DateOnly(2027, 7, 1),
                new DateOnly(2027, 12, 31),
                false,
                [new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 8, 1), 150.00m)],
                _usuarioId));
        }

        await using var ctxLeer = CrearContexto();
        var queryHandler = CrearQueryHandler(ctxLeer);

        var exInactivo = (await FluentActions.Invoking(() =>
                queryHandler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoInactivoId)))
            .Should().ThrowAsync<PlanDesembolsosNoEncontradoException>()).Which;
        exInactivo.EstadoHttp.Should().Be(404);
        exInactivo.Codigo.Should().Be("PLAN_DESEMBOLSOS_NO_ENCONTRADO");

        var exSinPlan = (await FluentActions.Invoking(() =>
                queryHandler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoSinPlanId)))
            .Should().ThrowAsync<PlanDesembolsosNoEncontradoException>()).Which;
        exSinPlan.EstadoHttp.Should().Be(404);
        exSinPlan.Codigo.Should().Be("PLAN_DESEMBOLSOS_NO_ENCONTRADO");

        var exProgNoExiste = (await FluentActions.Invoking(() =>
                queryHandler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(Guid.NewGuid(), periodoInactivoId)))
            .Should().ThrowAsync<ProgramaBecaNoEncontradoException>()).Which;
        exProgNoExiste.EstadoHttp.Should().Be(404);
        exProgNoExiste.Codigo.Should().Be("PROGRAMA_BECA_NO_ENCONTRADO");
    }

    private static ConfigurarPlanDesembolsosCommandHandler CrearCommandHandler(
        ProgramasDbContext contexto,
        IRelojConvocatorias reloj)
        => new(
            new ProgramaBecaRepository(contexto),
            contexto,
            new ConfigurarPlanDesembolsosCommandValidator(),
            reloj);

    private static ObtenerPlanDesembolsosInternoQueryHandler CrearQueryHandler(ProgramasDbContext contexto)
        => new(new ProgramaInternoReader(contexto));

    private ProgramasDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<ProgramasDbContext>()
            .UseNpgsql(
                _postgres.GetConnectionString(),
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    ProgramasDbContext.Esquema))
            .Options;

        return new ProgramasDbContext(opciones);
    }

    private static ProgramaBeca CrearProgramaActivo(string codigo, DateTimeOffset fechaBase)
    {
        var programa = ProgramaBeca.Crear(
            codigo,
            $"Programa {codigo}",
            "Programa para pruebas reales de plan de desembolsos en PostgreSQL.",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-I",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _usuarioId,
            fechaBase);

        programa.AsignarFondoDonante(_donanteId, "2026-I", 10000.00m, _usuarioId, fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _usuarioId,
            fechaBase);
        programa.Activar(_usuarioId, fechaBase);

        return programa;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }
}
