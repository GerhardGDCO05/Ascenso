using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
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

    [Fact]
    public async Task Debe_MantenerInvariantesSinDobleRestitucion_AnteConcurrenciaRealEntreJobYConfirmarOLiberarEnPostgres()
    {
        var fechaBase = new DateTimeOffset(2026, 8, 2, 10, 0, 0, TimeSpan.Zero);
        var programa = ProgramaBeca.Crear(
            "BECA-EXP-CONC",
            "Programa Concurrencia Expiración",
            "Programa para probar carrera entre job de expiración y /confirmar o /liberar.",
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

        var (resConfirmar, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Carrera confirmar", _usuarioId, fechaBase);
        var (resLiberar, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1500.00m, "Carrera liberar", _usuarioId, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var ahora = fechaBase.AddMinutes(5);
        var publicador = Substitute.For<IIntegrationEventPublisher>();
        publicador.PublicarAsync(Arg.Any<ReservaPresupuestoLiberada>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Carrera simultánea: job de expiración + /confirmar sobre resConfirmar + /liberar sobre resLiberar
        var tareaJob = Task.Run(async () =>
        {
            await using var ctxJob = CrearContexto();
            var handler = new ExpirarReservasPendientesCommandHandler(
                new ProgramaBecaRepository(ctxJob),
                new RelojFijo(ahora),
                publicador);
            return await new ExpirarReservasPendientesJob(handler).EjecutarAsync();
        });

        var tareaConfirmar = Task.Run<Exception?>(async () =>
        {
            await using var ctxConf = CrearContexto();
            var reloj = new RelojFijo(ahora);
            var handler = new ConfirmarReservaInternaCommandHandler(
                new ProgramaBecaRepository(ctxConf),
                new IdempotenciaOperacionStore(ctxConf, reloj),
                ctxConf,
                reloj,
                new ConfirmarReservaInternaCommandValidator());
            try
            {
                await handler.HandleAsync(new ConfirmarReservaInternaCommand(
                    programa.Id,
                    resConfirmar.Id,
                    "conc-confirmar-vencida",
                    _usuarioId));
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        });

        var tareaLiberar = Task.Run<(bool Exito, Exception? Error)>(async () =>
        {
            await using var ctxLib = CrearContexto();
            var reloj = new RelojFijo(ahora);
            var handler = new LiberarReservaInternaCommandHandler(
                new ProgramaBecaRepository(ctxLib),
                new IdempotenciaOperacionStore(ctxLib, reloj),
                ctxLib,
                publicador,
                reloj,
                new LiberarReservaInternaCommandValidator());
            try
            {
                await handler.HandleAsync(new LiberarReservaInternaCommand(
                    programa.Id,
                    resLiberar.Id,
                    "conc-liberar-vencida",
                    "Liberación concurrente",
                    _usuarioId));
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex);
            }
        });

        await Task.WhenAll(tareaJob, tareaConfirmar, tareaLiberar);

        var expiradasPorJob = await tareaJob;
        var errorConfirmar = await tareaConfirmar;
        var resultadoLiberar = await tareaLiberar;

        // /confirmar sobre reserva vencida SIEMPRE debe ser rechazada con 409 (RESERVA_EXPIRADA o TRANSICION_ESTADO_RESERVA_INVALIDA)
        errorConfirmar.Should().NotBeNull();
        errorConfirmar.Should().Match<Exception>(ex =>
            ex is ReservaPresupuestariaExpiradaException
            || ex is TransicionEstadoReservaInvalidaException);

        // Si /liberar no ganó la carrera (porque el job expiró primero o por concurrencia optimista), debe quedar consistente
        if (!resultadoLiberar.Exito)
        {
            resultadoLiberar.Error.Should().Match<Exception>(ex =>
                ex is TransicionEstadoReservaInvalidaException
                || ex is ExcepcionConflictoConcurrencia
                || ex is DbUpdateConcurrencyException);
        }

        // Una corrida posterior del job no debe expirar nada más (sin doble restitución)
        await using (var ctxPost = CrearContexto())
        {
            var handler = new ExpirarReservasPendientesCommandHandler(
                new ProgramaBecaRepository(ctxPost),
                new RelojFijo(ahora.AddMinutes(1)),
                publicador);
            (await new ExpirarReservasPendientesJob(handler).EjecutarAsync()).Should().Be(0);
        }

        await using var ctxVerif = CrearContexto();
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        var rConfVerif = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == resConfirmar.Id);
        var rLibVerif = await ctxVerif.ReservasPresupuestarias.SingleAsync(r => r.Id == resLiberar.Id);
        var idempConfirmar = await ctxVerif.RegistrosIdempotencia
            .SingleOrDefaultAsync(r => r.ClaveIdempotencia == "conc-confirmar-vencida");
        var movsSalida = await ctxVerif.MovimientosPresupuestarios
            .Where(m => m.ProgramaBecaId == programa.Id
                && (m.TipoMovimiento == TipoMovimientoPresupuestario.ExpiracionReserva
                    || m.TipoMovimiento == TipoMovimientoPresupuestario.LiberacionReserva))
            .ToListAsync();

        rConfVerif.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        rLibVerif.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        idempConfirmar.Should().BeNull("un rechazo 409 no debe persistir respuesta en idempotencia_operaciones");

        // Invariantes exactos: 0 reservado, 0 cupos reservados, 10000 disponible, 5 cupos disponibles, 2 movimientos de salida (1 por reserva)
        progVerif.PresupuestoReservado.Should().Be(0.00m);
        progVerif.CuposReservados.Should().Be(0);
        progVerif.ComprometidoBecasActivas.Should().Be(0.00m);
        progVerif.CuposOcupados.Should().Be(0);
        progVerif.PresupuestoDisponible.Should().Be(10000.00m);
        progVerif.CuposDisponibles.Should().Be(5);
        movsSalida.Should().HaveCount(2);
        (expiradasPorJob + (resultadoLiberar.Exito ? 1 : 0)).Should().Be(2);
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
