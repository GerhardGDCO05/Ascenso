using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class IdempotenciaReservasPostgreSqlTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000911");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000912");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000913");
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
    public async Task Debe_RecuperarAckPerdidoConReplay200_YRechazarPayloadDistintoCon409_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaActivo("BECA-IDEMP-01", 10000.00m, 5, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var ofertaId = Guid.Parse("01966000-0000-7000-8000-000000000921");
        var correlacion = Guid.Parse("01966000-0000-7000-8000-000000000922");
        var clave = $"oferta-{ofertaId:D}";
        var publicador = Substitute.For<IIntegrationEventPublisher>();

        // 1. Primera ejecución (persiste en PostgreSQL, simulando ACK perdido antes de llegar al cliente)
        Guid reservaIdOriginal;
        await using (var ctx1 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase);
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctx1),
                new IdempotenciaOperacionStore(ctx1, reloj),
                ctx1,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var res1 = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id,
                clave,
                "OFERTA_BECA",
                ofertaId,
                _periodoId,
                2000.00m,
                1,
                _usuarioId,
                correlacion));

            res1.EsReintento.Should().BeFalse();
            res1.Datos.Estado.Should().Be("PENDIENTE");
            reservaIdOriginal = res1.Datos.ReservaId;
        }

        // 2. Reintento idéntico tras ACK perdido -> 200 OK sin duplicar cupos ni presupuesto
        await using (var ctx2 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddSeconds(15));
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctx2),
                new IdempotenciaOperacionStore(ctx2, reloj),
                ctx2,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var res2 = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id,
                clave,
                "OFERTA_BECA",
                ofertaId,
                _periodoId,
                2000.00m,
                1,
                _usuarioId,
                correlacion));

            res2.EsReintento.Should().BeTrue();
            res2.Datos.ReservaId.Should().Be(reservaIdOriginal);
            res2.Datos.Estado.Should().Be("PENDIENTE");
            res2.Datos.Monto.Should().Be(2000.00m);
        }

        // 3. Misma clave con payload distinto -> 409 IDEMPOTENCY_KEY_CONFLICTO
        await using (var ctx3 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddSeconds(30));
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctx3),
                new IdempotenciaOperacionStore(ctx3, reloj),
                ctx3,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var conflicto = async () => await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id,
                clave,
                "OFERTA_BECA",
                ofertaId,
                _periodoId,
                3500.00m,
                1,
                _usuarioId,
                correlacion));

            var ex = (await conflicto.Should().ThrowAsync<IdempotencyKeyConflictoException>()).Which;
            ex.EstadoHttp.Should().Be(409);
            ex.Codigo.Should().Be("IDEMPOTENCY_KEY_CONFLICTO");
        }

        // Verificación directa en PostgreSQL
        await using var ctxVerif = CrearContexto();
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        var reservas = await ctxVerif.ReservasPresupuestarias.Where(r => r.ProgramaBecaId == programa.Id).ToListAsync();
        var movimientos = await ctxVerif.MovimientosPresupuestarios
            .Where(m => m.ProgramaBecaId == programa.Id && m.TipoMovimiento == TipoMovimientoPresupuestario.ReservaCupo)
            .ToListAsync();
        var registrosIdemp = await ctxVerif.RegistrosIdempotencia
            .Where(r => r.ClaveIdempotencia == clave)
            .ToListAsync();

        progVerif.PresupuestoReservado.Should().Be(2000.00m);
        progVerif.CuposReservados.Should().Be(1);
        progVerif.PresupuestoDisponible.Should().Be(8000.00m);
        reservas.Should().ContainSingle().Which.Id.Should().Be(reservaIdOriginal);
        movimientos.Should().ContainSingle().Which.CorrelacionId.Should().Be(correlacion);
        registrosIdemp.Should().ContainSingle();
    }

    [Fact]
    public async Task Debe_NoContaminarIdempotencia_Cuando_FallaAntesDePersistirPorSinCupoOPresupuesto()
    {
        var fechaBase = new DateTimeOffset(2026, 9, 2, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaActivo("BECA-IDEMP-02", 3000.00m, 1, fechaBase);
        var (reservaOcupante, _, _) = programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000000930"),
            _periodoId.ToString("D"),
            1500.00m,
            "Reserva ocupando el único cupo",
            _usuarioId,
            fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var ofertaId = Guid.Parse("01966000-0000-7000-8000-000000000931");
        var clave = $"oferta-{ofertaId:D}";
        var publicador = Substitute.For<IIntegrationEventPublisher>();

        // 1. Intento fallido por falta de cupo/presupuesto -> 409 SIN_CUPO_O_PRESUPUESTO sin persistir idempotencia
        await using (var ctxFallo = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase);
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctxFallo),
                new IdempotenciaOperacionStore(ctxFallo, reloj),
                ctxFallo,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var fallo = async () => await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id,
                clave,
                "OFERTA_BECA",
                ofertaId,
                _periodoId,
                2500.00m,
                1,
                _usuarioId));

            var ex = (await fallo.Should().ThrowAsync<SinCupoOPresupuestoException>()).Which;
            ex.EstadoHttp.Should().Be(409);
            ex.Codigo.Should().Be("SIN_CUPO_O_PRESUPUESTO");
        }

        await using (var ctxCheck = CrearContexto())
        {
            (await ctxCheck.RegistrosIdempotencia.CountAsync(r => r.ClaveIdempotencia == clave)).Should().Be(0);
            (await ctxCheck.ReservasPresupuestarias.CountAsync(r => r.ReferenciaExternaId == ofertaId)).Should().Be(0);
        }

        // 2. Tras liberar la reserva previa y restituir cupo/saldo, la misma clave puede usarse limpiamente
        await using (var ctxLiberar = CrearContexto())
        {
            var repo = new ProgramaBecaRepository(ctxLiberar);
            var prog = (await repo.ObtenerPorIdAsync(programa.Id))!;
            prog.LiberarReservaInterna(reservaOcupante.Id, "Liberación previa", _usuarioId, fechaBase.AddMinutes(1));
            await ctxLiberar.GuardarCambiosAsync();
        }

        await using (var ctxExito = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddMinutes(2));
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctxExito),
                new IdempotenciaOperacionStore(ctxExito, reloj),
                ctxExito,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var res = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id,
                clave,
                "OFERTA_BECA",
                ofertaId,
                _periodoId,
                2500.00m,
                1,
                _usuarioId));

            res.EsReintento.Should().BeFalse();
            res.Datos.Estado.Should().Be("PENDIENTE");
        }
    }

    [Fact]
    public async Task Debe_ManejarReservaExpiradaDuranteReintento_ConMismaClaveVsClaveNueva_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaActivo("BECA-IDEMP-03", 10000.00m, 5, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var oferta1 = Guid.Parse("01966000-0000-7000-8000-000000000941");
        var clave1 = $"oferta-{oferta1:D}";
        var oferta2 = Guid.Parse("01966000-0000-7000-8000-000000000942");
        var clave2 = $"oferta-{oferta2:D}";
        var publicador = Substitute.For<IIntegrationEventPublisher>();
        publicador.PublicarAsync(Arg.Any<ReservaPresupuestoLiberada>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        Guid reserva1Id;
        Guid reserva2Id;
        await using (var ctxCreacion = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase);
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctxCreacion),
                new IdempotenciaOperacionStore(ctxCreacion, reloj),
                ctxCreacion,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var r1 = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id, clave1, "OFERTA_BECA", oferta1, _periodoId, 2000.00m, 1, _usuarioId));
            reserva1Id = r1.Datos.ReservaId;

            var r2 = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id, clave2, "OFERTA_BECA", oferta2, _periodoId, 1500.00m, 1, _usuarioId));
            reserva2Id = r2.Datos.ReservaId;
        }

        // Antes del job: confirmar reserva2 ya vencida con clave nueva -> 409 RESERVA_EXPIRADA sin registrar idempotencia
        var claveConfirmarVencida = $"confirmar-{oferta2:D}";
        await using (var ctxConfVencida = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddMinutes(5));
            var handler = new ConfirmarReservaInternaCommandHandler(
                new ProgramaBecaRepository(ctxConfVencida),
                new IdempotenciaOperacionStore(ctxConfVencida, reloj),
                ctxConfVencida,
                reloj,
                new ConfirmarReservaInternaCommandValidator());

            var fallo = async () => await handler.HandleAsync(new ConfirmarReservaInternaCommand(
                programa.Id, reserva2Id, claveConfirmarVencida, _usuarioId));
            (await fallo.Should().ThrowAsync<ReservaPresupuestariaExpiradaException>())
                .Which.Codigo.Should().Be("RESERVA_EXPIRADA");
        }

        // Ejecutar expiración por TTL: ambas reservas vencidas pasan a LIBERADA y restituyen saldo
        await using (var ctxJob = CrearContexto())
        {
            var expHandler = new ExpirarReservasPendientesCommandHandler(
                new ProgramaBecaRepository(ctxJob),
                new RelojFijo(fechaBase.AddMinutes(6)),
                publicador);
            (await expHandler.HandleAsync(new ExpirarReservasPendientesCommand(_usuarioId))).Should().Be(2);
        }

        // Replay de POST /reservas con la misma Idempotency-Key tras expirar: devuelve DTO cacheado sin volver a descontar
        await using (var ctxReplay = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddMinutes(7));
            var handler = new ReservarPresupuestoInternoCommandHandler(
                new ProgramaBecaRepository(ctxReplay),
                new IdempotenciaOperacionStore(ctxReplay, reloj),
                ctxReplay,
                publicador,
                reloj,
                new ReservarPresupuestoInternoCommandValidator());

            var replay = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programa.Id, clave1, "OFERTA_BECA", oferta1, _periodoId, 2000.00m, 1, _usuarioId));
            replay.EsReintento.Should().BeTrue();
            replay.Datos.ReservaId.Should().Be(reserva1Id);
        }

        // Confirmar reserva1 ya expirada por el job con clave nueva -> 409 TRANSICION_ESTADO_RESERVA_INVALIDA
        var claveConfirmarExpirada = $"confirmar-{oferta1:D}";
        await using (var ctxConfJob = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddMinutes(8));
            var handler = new ConfirmarReservaInternaCommandHandler(
                new ProgramaBecaRepository(ctxConfJob),
                new IdempotenciaOperacionStore(ctxConfJob, reloj),
                ctxConfJob,
                reloj,
                new ConfirmarReservaInternaCommandValidator());

            var fallo = async () => await handler.HandleAsync(new ConfirmarReservaInternaCommand(
                programa.Id, reserva1Id, claveConfirmarExpirada, _usuarioId));
            (await fallo.Should().ThrowAsync<TransicionEstadoReservaInvalidaException>())
                .Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");
        }

        await using var ctxVerif = CrearContexto();
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        progVerif.PresupuestoReservado.Should().Be(0.00m);
        progVerif.CuposReservados.Should().Be(0);
        progVerif.PresupuestoDisponible.Should().Be(10000.00m);
        (await ctxVerif.RegistrosIdempotencia.CountAsync(r => r.ClaveIdempotencia == claveConfirmarVencida)).Should().Be(0);
        (await ctxVerif.RegistrosIdempotencia.CountAsync(r => r.ClaveIdempotencia == claveConfirmarExpirada)).Should().Be(0);
    }

    [Fact]
    public async Task Debe_ConvergerSinDobleDescuento_AnteColisionConcurrenteSobreIndiceUnicoDeIdempotencia()
    {
        var fechaBase = new DateTimeOffset(2026, 9, 4, 10, 0, 0, TimeSpan.Zero);
        var clave = $"colision-concurrente-{Guid.NewGuid():N}";
        const string operacion = "PROGRAMA_RESERVAR";
        var huella = new string('a', 64);
        var barrera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tareas = Enumerable.Range(1, 4).Select(async indice =>
        {
            await barrera.Task;
            await using var ctx = CrearContexto();
            var store = new IdempotenciaOperacionStore(ctx, new RelojFijo(fechaBase));
            var reservaCandidata = Guid.CreateVersion7();

            return await store.EjecutarAsync(
                clave,
                operacion,
                huella,
                estadoHttpExito: 201,
                _ => Task.FromResult(new AcusePruebaIdempotencia(reservaCandidata, indice)),
                CancellationToken.None);
        }).ToArray();

        barrera.SetResult();
        var resultados = await Task.WhenAll(tareas);

        var idsDistintos = resultados.Select(r => r.Respuesta.ReservaId).Distinct().ToList();
        idsDistintos.Should().ContainSingle("todas las peticiones concurrentes deben converger al mismo resultado comprometido");
        resultados.Count(r => !r.EsReintento).Should().Be(1);
        resultados.Count(r => r.EsReintento).Should().Be(3);

        await using var ctxVerif = CrearContexto();
        (await ctxVerif.RegistrosIdempotencia.CountAsync(r => r.ClaveIdempotencia == clave && r.Operacion == operacion))
            .Should().Be(1);
    }

    private sealed record AcusePruebaIdempotencia(Guid ReservaId, int Ganador);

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

    private static ProgramaBeca CrearProgramaActivo(
        string codigo,
        decimal presupuesto,
        int cupoTotal,
        DateTimeOffset fechaBase)
    {
        var programa = ProgramaBeca.Crear(
            codigo,
            $"Programa {codigo}",
            "Programa para pruebas reales de idempotencia en PostgreSQL.",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            cupoTotal,
            8,
            "2026-I",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _usuarioId,
            fechaBase);

        programa.AsignarFondoDonante(_donanteId, "2026-I", presupuesto, _usuarioId, fechaBase);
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
