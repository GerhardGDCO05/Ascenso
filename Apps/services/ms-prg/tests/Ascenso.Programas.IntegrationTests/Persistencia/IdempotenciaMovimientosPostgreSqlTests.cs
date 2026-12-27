using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class IdempotenciaMovimientosPostgreSqlTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000951");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000952");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000953");
    private static readonly Guid _becaId = Guid.Parse("01966000-0000-7000-8000-000000000954");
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
    public async Task Debe_PersistirAckDurable_Replay200_YRechazarPayloadDistintoCon409_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaConBecaActiva("BECA-MOV-PG-01", 10000.00m, 2000.00m, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var referenciaId = Guid.Parse("01966000-0000-7000-8000-000000000961");
        var correlacionId = Guid.Parse("01966000-0000-7000-8000-000000000962");
        var clave = $"desembolso-confirmado-{referenciaId:D}";

        // 1. Ejecución inicial -> persiste movimiento e idempotencia en PostgreSQL
        Guid movimientoIdOriginal;
        string huellaOriginal;
        await using (var ctx1 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase);
            var handler = CrearCommandHandler(ctx1, reloj);

            var res1 = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "DESEMBOLSO_CONFIRMADO",
                500.00m,
                _usuarioId,
                correlacionId));

            res1.EsReintento.Should().BeFalse();
            res1.Datos.Estado.Should().Be("REGISTRADO");
            res1.Datos.ReferenciaId.Should().Be(referenciaId);
            res1.Datos.ClaveIdempotencia.Should().Be(clave);
            res1.Datos.HuellaPayload.Should().NotBeNullOrWhiteSpace();
            movimientoIdOriginal = res1.Datos.MovimientoId;
            huellaOriginal = res1.Datos.HuellaPayload!;
        }

        // 2. Replay idéntico tras ACK perdido -> 200 OK sin duplicar movimientos ni alterar saldos
        await using (var ctx2 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddSeconds(15));
            var handler = CrearCommandHandler(ctx2, reloj);

            var res2 = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "DESEMBOLSO_CONFIRMADO",
                500.00m,
                _usuarioId,
                correlacionId));

            res2.EsReintento.Should().BeTrue();
            res2.Datos.MovimientoId.Should().Be(movimientoIdOriginal);
            res2.Datos.ReferenciaId.Should().Be(referenciaId);
            res2.Datos.ClaveIdempotencia.Should().Be(clave);
            res2.Datos.Estado.Should().Be("REGISTRADO");
            res2.Datos.HuellaPayload.Should().Be(huellaOriginal);
        }

        // 3. Misma clave con payload distinto -> 409 IDEMPOTENCY_KEY_CONFLICTO
        await using (var ctx3 = CrearContexto())
        {
            var reloj = new RelojFijo(fechaBase.AddSeconds(30));
            var handler = CrearCommandHandler(ctx3, reloj);

            var conflicto = async () => await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "DESEMBOLSO_CONFIRMADO",
                750.00m,
                _usuarioId,
                correlacionId));

            var ex = (await conflicto.Should().ThrowAsync<IdempotencyKeyConflictoException>()).Which;
            ex.EstadoHttp.Should().Be(409);
            ex.Codigo.Should().Be("IDEMPOTENCY_KEY_CONFLICTO");
        }

        // Verificación directa en PostgreSQL
        await using var ctxVerif = CrearContexto();
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        var movimientos = await ctxVerif.MovimientosPresupuestarios
            .Where(m => m.ProgramaBecaId == programa.Id && m.TipoMovimiento == TipoMovimientoPresupuestario.ConfirmacionDesembolso)
            .ToListAsync();
        var registrosIdemp = await ctxVerif.RegistrosIdempotencia
            .Where(r => r.ClaveIdempotencia == clave
                && r.Operacion == RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia)
            .ToListAsync();

        progVerif.ComprometidoBecasActivas.Should().Be(1500.00m);
        progVerif.PresupuestoEjecutado.Should().Be(500.00m);
        progVerif.PresupuestoDisponible.Should().Be(8000.00m);
        movimientos.Should().ContainSingle();
        movimientos[0].Id.Should().Be(movimientoIdOriginal);
        movimientos[0].BecaId.Should().Be(_becaId);
        movimientos[0].ReferenciaExternaId.Should().Be(referenciaId);
        movimientos[0].CorrelacionId.Should().Be(correlacionId);
        registrosIdemp.Should().ContainSingle().Which.HuellaPayload.Should().Be(huellaOriginal);
    }

    [Fact]
    public async Task Debe_NoContaminarIdempotencia_Cuando_FallaPorSaldoComprometidoInsuficiente_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 10, 2, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaConBecaActiva("BECA-MOV-PG-02", 10000.00m, 400.00m, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var referenciaId = Guid.Parse("01966000-0000-7000-8000-000000000971");
        var clave = $"desembolso-insuficiente-{referenciaId:D}";

        // 1. Intento fallido por saldo comprometido insuficiente -> 409 sin registrar idempotencia
        await using (var ctxFallo = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxFallo, new RelojFijo(fechaBase));

            var accion = async () => await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "DESEMBOLSO_CONFIRMADO",
                1000.00m,
                _usuarioId));

            var ex = (await accion.Should().ThrowAsync<SaldoComprometidoInsuficienteException>()).Which;
            ex.EstadoHttp.Should().Be(409);
            ex.Codigo.Should().Be("SALDO_COMPROMETIDO_INSUFICIENTE");
        }

        await using (var ctxCheck = CrearContexto())
        {
            (await ctxCheck.RegistrosIdempotencia.CountAsync(r => r.ClaveIdempotencia == clave)).Should().Be(0);
            (await ctxCheck.MovimientosPresupuestarios.CountAsync(m => m.ReferenciaExternaId == referenciaId)).Should().Be(0);
        }

        // 2. Tras activar más saldo comprometido, la misma clave puede usarse limpiamente
        await using (var ctxAmpliar = CrearContexto())
        {
            var repo = new ProgramaBecaRepository(ctxAmpliar);
            var prog = (await repo.ObtenerPorIdAsync(programa.Id))!;
            var (res, _, _) = prog.ReservarPresupuesto(
                Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Reserva adicional", _usuarioId, fechaBase.AddMinutes(1));
            prog.ConfirmarReservaInterna(res.Id, _usuarioId, fechaBase.AddMinutes(1));
            prog.ActivarReservaInterna(res.Id, _usuarioId, fechaBase.AddMinutes(1));
            await ctxAmpliar.GuardarCambiosAsync();
        }

        await using (var ctxExito = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxExito, new RelojFijo(fechaBase.AddMinutes(2)));
            var res = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "DESEMBOLSO_CONFIRMADO",
                1000.00m,
                _usuarioId));

            res.EsReintento.Should().BeFalse();
            res.Datos.Estado.Should().Be("REGISTRADO");
        }
    }

    [Fact]
    public async Task Debe_RecuperarAckPerdidoPorClave_CompletarHuellaHistorica_YResponder404EnAusenteOOtroPrograma_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 10, 3, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaConBecaActiva("BECA-MOV-PG-03", 10000.00m, 2000.00m, fechaBase);
        var otroPrograma = CrearProgramaConBecaActiva("BECA-MOV-PG-04", 10000.00m, 2000.00m, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.ProgramasBeca.AddAsync(otroPrograma);
            await ctxSeed.GuardarCambiosAsync();
        }

        var referenciaId = Guid.Parse("01966000-0000-7000-8000-000000000981");
        var clave = $"suspension:beca-{referenciaId:D}";

        Guid movimientoId;
        string huellaEsperada;
        await using (var ctxPost = CrearContexto())
        {
            var handler = CrearCommandHandler(ctxPost, new RelojFijo(fechaBase));
            var res = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                clave,
                _becaId,
                _periodoId,
                referenciaId,
                "SUSPENSION",
                2000.00m,
                _usuarioId));

            movimientoId = res.Datos.MovimientoId;
            huellaEsperada = res.Datos.HuellaPayload!;
        }

        // 1. Reconciliación directa vía GET /por-clave/{clave}
        await using (var ctxGet = CrearContexto())
        {
            var queryHandler = CrearQueryHandler(ctxGet, new RelojFijo(fechaBase.AddMinutes(1)));
            var acuse = await queryHandler.HandleAsync(
                new ObtenerMovimientoPresupuestoPorClaveQuery(programa.Id, clave));

            acuse.MovimientoId.Should().Be(movimientoId);
            acuse.ReferenciaId.Should().Be(referenciaId);
            acuse.ClaveIdempotencia.Should().Be(clave);
            acuse.Estado.Should().Be("REGISTRADO");
            acuse.HuellaPayload.Should().Be(huellaEsperada);
        }

        // 2. Fallback de huellaPayload desde columna huella_payload cuando el JSON histórico no la incluía
        await using (var ctxHistorico = CrearContexto())
        {
            var jsonSinHuella =
                $$"""{"movimientoId":"{{movimientoId:D}}","referenciaId":"{{referenciaId:D}}","claveIdempotencia":"{{clave}}","estado":"REGISTRADO"}""";
            await ctxHistorico.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE programas.idempotencia_operaciones SET respuesta_json = {jsonSinHuella}::jsonb WHERE clave_idempotencia = {clave}");
        }

        await using (var ctxGetFallback = CrearContexto())
        {
            var queryHandler = CrearQueryHandler(ctxGetFallback, new RelojFijo(fechaBase.AddMinutes(2)));
            var acuseFallback = await queryHandler.HandleAsync(
                new ObtenerMovimientoPresupuestoPorClaveQuery(programa.Id, clave));

            acuseFallback.MovimientoId.Should().Be(movimientoId);
            acuseFallback.HuellaPayload.Should().Be(huellaEsperada);
        }

        // 3. 404 para otro programa (aislamiento) y para clave inexistente
        await using (var ctx404 = CrearContexto())
        {
            var queryHandler = CrearQueryHandler(ctx404, new RelojFijo(fechaBase.AddMinutes(3)));

            var exOtro = (await FluentActions.Invoking(() =>
                    queryHandler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(otroPrograma.Id, clave)))
                .Should().ThrowAsync<MovimientoPresupuestoNoEncontradoException>()).Which;
            exOtro.EstadoHttp.Should().Be(404);
            exOtro.Codigo.Should().Be("MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");

            var exAusente = (await FluentActions.Invoking(() =>
                    queryHandler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(programa.Id, "clave-ausente")))
                .Should().ThrowAsync<MovimientoPresupuestoNoEncontradoException>()).Which;
            exAusente.EstadoHttp.Should().Be(404);
            exAusente.Codigo.Should().Be("MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");
        }
    }

    [Fact]
    public async Task Debe_ConvergerSinDobleMovimiento_AnteColisionConcurrenteSobreIndiceUnicoDeIdempotencia()
    {
        var fechaBase = new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.Zero);
        var clave = $"mov-colision-concurrente-{Guid.NewGuid():N}";
        var huella = new string('b', 64);
        var barrera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tareas = Enumerable.Range(1, 4).Select(async indice =>
        {
            await barrera.Task;
            await using var ctx = CrearContexto();
            var store = new IdempotenciaOperacionStore(ctx, new RelojFijo(fechaBase));
            var movimientoCandidato = Guid.CreateVersion7();

            return await store.EjecutarAsync(
                clave,
                RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia,
                huella,
                estadoHttpExito: 200,
                _ => Task.FromResult(new AcuseConcurrentePrueba(movimientoCandidato, indice)),
                CancellationToken.None);
        }).ToArray();

        barrera.SetResult();
        var resultados = await Task.WhenAll(tareas);

        resultados.Select(r => r.Respuesta.MovimientoId).Distinct().Should().ContainSingle(
            "todas las peticiones concurrentes deben converger al mismo movimiento comprometido");
        resultados.Count(r => !r.EsReintento).Should().Be(1);
        resultados.Count(r => r.EsReintento).Should().Be(3);

        await using var ctxVerif = CrearContexto();
        (await ctxVerif.RegistrosIdempotencia.CountAsync(
            r => r.ClaveIdempotencia == clave
                && r.Operacion == RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia))
            .Should().Be(1);
    }

    [Fact]
    public async Task Debe_RechazarCon409ConflictoConcurrencia_Cuando_DesembolsoYRevocacionCompitenSobreElMismoPrograma_EnPostgresReal()
    {
        var fechaBase = new DateTimeOffset(2026, 10, 5, 10, 0, 0, TimeSpan.Zero);
        var programa = CrearProgramaConBecaActiva("BECA-MOV-PG-05", 10000.00m, 2000.00m, fechaBase);

        await using (var ctxSeed = CrearContexto())
        {
            await ctxSeed.ProgramasBeca.AddAsync(programa);
            await ctxSeed.GuardarCambiosAsync();
        }

        var claveDesembolso = $"desembolso-conc-{Guid.NewGuid():N}";
        var claveRevocacion = $"revocacion-conc-{Guid.NewGuid():N}";
        var refDesembolso = Guid.Parse("01966000-0000-7000-8000-000000000996");
        var refRevocacion = Guid.Parse("01966000-0000-7000-8000-000000000997");

        // Barrera determinista: ambos contextos leen el ProgramaBeca en la misma Version;
        // primero confirma DESEMBOLSO_CONFIRMADO y luego REVOCACION intenta persistir sobre la Version obsoleta.
        var desembolsoLeyo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var revocacionLeyo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var desembolsoConfirmo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timeoutDefensivo = TimeSpan.FromSeconds(10);

        var tareaDesembolso = Task.Run(async () =>
        {
            await using var ctx = CrearContexto();
            var reloj = new RelojFijo(fechaBase);
            var repo = new ProgramaBecaRepositoryConBarrera(
                new ProgramaBecaRepository(ctx),
                async () =>
                {
                    desembolsoLeyo.TrySetResult();
                    await revocacionLeyo.Task.WaitAsync(timeoutDefensivo);
                });
            var handler = new RegistrarMovimientoPresupuestoInternoCommandHandler(
                repo,
                new IdempotenciaOperacionStore(ctx, reloj),
                ctx,
                reloj,
                new RegistrarMovimientoPresupuestoInternoCommandValidator());

            var res = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                claveDesembolso,
                _becaId,
                _periodoId,
                refDesembolso,
                "DESEMBOLSO_CONFIRMADO",
                500.00m,
                _usuarioId));

            desembolsoConfirmo.TrySetResult();
            return res;
        });

        var tareaRevocacion = Task.Run(async () =>
        {
            await using var ctx = CrearContexto();
            var reloj = new RelojFijo(fechaBase.AddSeconds(1));
            var repo = new ProgramaBecaRepositoryConBarrera(
                new ProgramaBecaRepository(ctx),
                async () =>
                {
                    await desembolsoLeyo.Task.WaitAsync(timeoutDefensivo);
                    revocacionLeyo.TrySetResult();
                    await desembolsoConfirmo.Task.WaitAsync(timeoutDefensivo);
                });
            var handler = new RegistrarMovimientoPresupuestoInternoCommandHandler(
                repo,
                new IdempotenciaOperacionStore(ctx, reloj),
                ctx,
                reloj,
                new RegistrarMovimientoPresupuestoInternoCommandValidator());

            return await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                claveRevocacion,
                _becaId,
                _periodoId,
                refRevocacion,
                "REVOCACION",
                2000.00m,
                _usuarioId));
        });

        var resultadoDesembolso = await tareaDesembolso.WaitAsync(timeoutDefensivo);
        resultadoDesembolso.EsReintento.Should().BeFalse();
        resultadoDesembolso.Datos.Estado.Should().Be("REGISTRADO");

        var exConcurrencia = (await FluentActions.Invoking(() => tareaRevocacion.WaitAsync(timeoutDefensivo))
            .Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        exConcurrencia.EstadoHttp.Should().Be(409);
        exConcurrencia.Codigo.Should().Be("CONFLICTO_CONCURRENCIA");

        // Verificación directa en PostgreSQL: saldos íntegros y 0 filas residuales para la revocación rechazada
        await using var ctxVerif = CrearContexto();
        var progVerif = await ctxVerif.ProgramasBeca.SingleAsync(p => p.Id == programa.Id);
        progVerif.ComprometidoBecasActivas.Should().Be(1500.00m);
        progVerif.PresupuestoEjecutado.Should().Be(500.00m);
        progVerif.PresupuestoDisponible.Should().Be(8000.00m);
        progVerif.CuposOcupados.Should().Be(1);
        progVerif.CuposDisponibles.Should().Be(4);

        (await ctxVerif.MovimientosPresupuestarios.CountAsync(
            m => m.ProgramaBecaId == programa.Id && m.ReferenciaExternaId == refDesembolso)).Should().Be(1);
        (await ctxVerif.MovimientosPresupuestarios.CountAsync(
            m => m.ProgramaBecaId == programa.Id && m.ReferenciaExternaId == refRevocacion)).Should().Be(0);
        (await ctxVerif.RegistrosIdempotencia.CountAsync(
            r => r.ClaveIdempotencia == claveDesembolso)).Should().Be(1);
        (await ctxVerif.RegistrosIdempotencia.CountAsync(
            r => r.ClaveIdempotencia == claveRevocacion)).Should().Be(0);
    }

    private sealed class ProgramaBecaRepositoryConBarrera(
        IProgramaBecaRepository interno,
        Func<Task> despuesDeLeerAsync) : IProgramaBecaRepository
    {
        public async Task<ProgramaBeca?> ObtenerPorIdAsync(Guid programaId, CancellationToken cancellationToken = default)
        {
            var programa = await interno.ObtenerPorIdAsync(programaId, cancellationToken);
            await despuesDeLeerAsync();
            return programa;
        }

        public Task<bool> ExisteCodigoAsync(string codigo, CancellationToken cancellationToken = default)
            => interno.ExisteCodigoAsync(codigo, cancellationToken);

        public Task AgregarAsync(ProgramaBeca programa, CancellationToken cancellationToken = default)
            => interno.AgregarAsync(programa, cancellationToken);

        public Task<(IReadOnlyList<ProgramaBeca> Items, int TotalCount)> ConsultarPaginadoAsync(
            int pagina,
            int tamanoPagina,
            EstadoProgramaBeca? estado,
            string? periodoInicialId,
            ModalidadCobertura? modalidadCobertura,
            string? busqueda,
            CancellationToken cancellationToken = default)
            => interno.ConsultarPaginadoAsync(
                pagina, tamanoPagina, estado, periodoInicialId, modalidadCobertura, busqueda, cancellationToken);

        public Task<(ProgramaBeca Programa, ReservaPresupuestaria Reserva, MovimientoPresupuestario Movimiento, bool YaExistia)> ReservarPresupuestoAtomicoAsync(
            Guid programaId,
            Guid referenciaExternaId,
            string periodoAcademicoId,
            decimal monto,
            string descripcion,
            Guid usuarioAutorId,
            CancellationToken cancellationToken = default)
            => interno.ReservarPresupuestoAtomicoAsync(
                programaId, referenciaExternaId, periodoAcademicoId, monto, descripcion, usuarioAutorId, cancellationToken);

        public Task<(ProgramaBeca Programa, ReservaPresupuestaria Reserva, MovimientoPresupuestario Movimiento)> ReservarPresupuestoInternoAtomicoAsync(
            Guid programaId,
            TipoReservaPresupuestaria tipoReserva,
            Guid referenciaExternaId,
            string periodoAcademicoId,
            decimal monto,
            int cupos,
            string descripcion,
            Guid usuarioAutorId,
            DateTimeOffset fechaReserva,
            DateTimeOffset expiraEn,
            Guid? correlacionId = null,
            CancellationToken cancellationToken = default)
            => interno.ReservarPresupuestoInternoAtomicoAsync(
                programaId, tipoReserva, referenciaExternaId, periodoAcademicoId, monto, cupos, descripcion, usuarioAutorId, fechaReserva, expiraEn, correlacionId, cancellationToken);

        public Task<(IReadOnlyList<MovimientoPresupuestario> Items, int TotalCount)> ConsultarMovimientosPaginadosAsync(
            Guid programaId,
            int pagina,
            int tamanoPagina,
            TipoMovimientoPresupuestario? tipoMovimiento,
            string? periodoAcademicoId,
            Guid? referenciaExternaId,
            CancellationToken cancellationToken = default)
            => interno.ConsultarMovimientosPaginadosAsync(
                programaId, pagina, tamanoPagina, tipoMovimiento, periodoAcademicoId, referenciaExternaId, cancellationToken);

        public Task<bool> BecaEstaSuspendidaEnProgramaAsync(Guid programaId, Guid becaId, CancellationToken cancellationToken = default)
            => interno.BecaEstaSuspendidaEnProgramaAsync(programaId, becaId, cancellationToken);

        public Task<bool> BecaTieneCierreTerminalEnProgramaAsync(Guid programaId, Guid becaId, CancellationToken cancellationToken = default)
            => interno.BecaTieneCierreTerminalEnProgramaAsync(programaId, becaId, cancellationToken);

        public Task<bool> ReferenciaTieneCierreTerminalEnProgramaAsync(Guid programaId, Guid referenciaExternaId, CancellationToken cancellationToken = default)
            => interno.ReferenciaTieneCierreTerminalEnProgramaAsync(programaId, referenciaExternaId, cancellationToken);

        public Task<IReadOnlyList<(Guid ReservaId, Guid ProgramaBecaId)>> ObtenerReservasPendientesVencidasAsync(
            DateTimeOffset ahoraUtc,
            int limiteLote = 100,
            CancellationToken cancellationToken = default)
            => interno.ObtenerReservasPendientesVencidasAsync(ahoraUtc, limiteLote, cancellationToken);

        public Task<ResultadoExpiracionReserva?> ExpirarReservaPendienteAtomicaAsync(
            Guid programaId,
            Guid reservaId,
            DateTimeOffset ahoraUtc,
            Guid usuarioSistemaId,
            Guid correlacionId,
            Func<ResultadoExpiracionReserva, CancellationToken, Task>? alExpirarAsync = null,
            CancellationToken cancellationToken = default)
            => interno.ExpirarReservaPendienteAtomicaAsync(
                programaId, reservaId, ahoraUtc, usuarioSistemaId, correlacionId, alExpirarAsync, cancellationToken);
    }

    private sealed record AcuseConcurrentePrueba(Guid MovimientoId, int Ganador);

    private static RegistrarMovimientoPresupuestoInternoCommandHandler CrearCommandHandler(
        ProgramasDbContext contexto,
        IRelojConvocatorias reloj)
        => new(
            new ProgramaBecaRepository(contexto),
            new IdempotenciaOperacionStore(contexto, reloj),
            contexto,
            reloj,
            new RegistrarMovimientoPresupuestoInternoCommandValidator());

    private static ObtenerMovimientoPresupuestoPorClaveQueryHandler CrearQueryHandler(
        ProgramasDbContext contexto,
        IRelojConvocatorias reloj)
        => new(
            new IdempotenciaOperacionStore(contexto, reloj),
            new ProgramaInternoReader(contexto));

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

    private static ProgramaBeca CrearProgramaConBecaActiva(
        string codigo,
        decimal presupuesto,
        decimal montoBeca,
        DateTimeOffset fechaBase)
    {
        var programa = ProgramaBeca.Crear(
            codigo,
            $"Programa {codigo}",
            "Programa para pruebas reales de idempotencia de movimientos en PostgreSQL.",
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

        programa.AsignarFondoDonante(_donanteId, "2026-I", presupuesto, _usuarioId, fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _usuarioId,
            fechaBase);
        programa.Activar(_usuarioId, fechaBase);

        var (res, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(), _periodoId.ToString("D"), montoBeca, "Reserva inicial", _usuarioId, fechaBase);
        programa.ConfirmarReservaInterna(res.Id, _usuarioId, fechaBase);
        programa.ActivarReservaInterna(res.Id, _usuarioId, fechaBase);

        return programa;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }
}
