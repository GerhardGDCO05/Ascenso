using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Trabajos;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Trabajos;

public sealed class ExpirarReservasPendientesIntegrationTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000755");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000756");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000757");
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
    public async Task Debe_ExpirarSoloReservasPendientesVencidas_ExcluirConfirmadasYActivadas_YSerIdempotenteEnConcurrencia()
    {
        var fechaBase = new DateTimeOffset(2026, 8, 1, 10, 0, 0, TimeSpan.Zero);
        var programa = ProgramaBeca.Crear(
            "BECA-EXP-JOB",
            "Programa Expiración",
            "Programa para probar expiración de reservas pendientes.",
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

        var (vencida, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Vencida", _usuarioId, fechaBase);
        var (vigente, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Vigente", _usuarioId, fechaBase.AddMinutes(3));
        var (confirmada, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Confirmada", _usuarioId, fechaBase);
        programa.ConfirmarReservaInterna(confirmada.Id, _usuarioId, fechaBase.AddMinutes(1));
        var (activada, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Activada", _usuarioId, fechaBase);
        programa.ConfirmarReservaInterna(activada.Id, _usuarioId, fechaBase.AddMinutes(1));
        programa.ActivarReservaInterna(activada.Id, _usuarioId, fechaBase.AddMinutes(2));

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var ahora = fechaBase.AddMinutes(5);
        var publicador = Substitute.For<IIntegrationEventPublisher>();
        publicador.PublicarAsync(Arg.Any<ReservaPresupuestoLiberada>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Ejecutar 3 workers simultáneos contra la misma reserva vencida
        var resultados = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            await using var ctxJob = CrearContexto();
            var handler = new ExpirarReservasPendientesCommandHandler(
                new ProgramaBecaRepository(ctxJob),
                new RelojFijo(ahora),
                publicador);
            var job = new ExpirarReservasPendientesJob(handler);
            return await job.EjecutarAsync();
        }));

        resultados.Sum().Should().Be(1);

        // Re-ejecución posterior debe expirar 0
        await using (var ctxSegundo = CrearContexto())
        {
            var handler = new ExpirarReservasPendientesCommandHandler(
                new ProgramaBecaRepository(ctxSegundo),
                new RelojFijo(ahora),
                publicador);
            var expiradas = await new ExpirarReservasPendientesJob(handler).EjecutarAsync();
            expiradas.Should().Be(0);
        }

        await using var ctxVerif = CrearContexto();
        var resVencida = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == vencida.Id);
        var resVigente = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == vigente.Id);
        var resConfirmada = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == confirmada.Id);
        var resActivada = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == activada.Id);
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        var movsExpiracion = await ctxVerif.MovimientosPresupuestarios
            .Where(m => m.ProgramaBecaId == programa.Id && m.TipoMovimiento == TipoMovimientoPresupuestario.ExpiracionReserva)
            .ToListAsync();

        resVencida.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        resVencida.MotivoLiberacion.Should().Be("EXPIRACION_AUTOMATICA_TTL");
        resVigente.Estado.Should().Be(EstadoReservaPresupuestaria.Reservada);
        resConfirmada.Estado.Should().Be(EstadoReservaPresupuestaria.Confirmada);
        resActivada.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);

        progVerif.PresupuestoReservado.Should().Be(2000.00m);
        progVerif.CuposReservados.Should().Be(2);
        progVerif.ComprometidoBecasActivas.Should().Be(1000.00m);
        progVerif.CuposOcupados.Should().Be(1);
        movsExpiracion.Should().HaveCount(1);

        await publicador.Received(1).PublicarAsync(
            Arg.Is<ReservaPresupuestoLiberada>(e => e.ReservaId == vencida.Id && e.Motivo == "EXPIRACION_AUTOMATICA_TTL"),
            Arg.Any<CancellationToken>());
    }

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

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }
}
