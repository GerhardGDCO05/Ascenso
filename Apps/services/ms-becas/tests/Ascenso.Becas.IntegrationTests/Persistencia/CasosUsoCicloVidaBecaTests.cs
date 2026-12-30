using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.UnidadDeTrabajo;
using Ascenso.Becas.Infrastructure.Adapters.Trabajos;
using Ascenso.Contratos.Auditoria;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class CasosUsoCicloVidaBecaTests
{
    private readonly PostgreSqlFixture _fixture;

    public CasosUsoCicloVidaBecaTests(PostgreSqlFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuspensionYReanudacionActualizanBecaYCuotasEnUnaTransaccion(
        bool indefinida)
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var outbox = new OutboxPrueba();
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, outbox: outbox, movimientos: movimientos);
        var inicio = new DateOnly(2026, 9, 1);
        DateOnly? fechaRevision = indefinida ? null : inicio.AddDays(30);

        var suspensionId = await casos.HandleAsync(new SuspenderBecaCommand(
            becaId, TipoSuspensionBeca.Manual, "Suspensión documentada",
            "Entregar constancia", inicio, fechaRevision, indefinida,
            "Suspensión autorizada por coordinación"));
        db.ChangeTracker.Clear();
        var suspendida = await new BecaRepository(db).ObtenerPorIdAsync(becaId);
        Assert.NotNull(suspendida);
        Assert.Equal(EstadoBeca.Suspendida, suspendida.Estado);
        Assert.Equal(1500m, suspendida.MontoComprometidoPeriodoActual);
        Assert.Equal(suspensionId, Assert.Single(suspendida.Suspensiones).Id);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToArrayAsync(), cuota => Assert.Equal(EstadoDesembolso.Suspendido, cuota.Estado));
        Assert.Equal(fechaRevision, Assert.Single(outbox.Eventos
            .OfType<DesembolsosBecaSuspendidosEvento>()).FechaRevisionProgramada);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            casos.HandleAsync(new SuspenderBecaCommand(
                becaId, TipoSuspensionBeca.Manual, "Suspensión documentada",
                "Entregar constancia", inicio, fechaRevision, indefinida,
                "Suspensión autorizada por coordinación")));
        Assert.Single(outbox.Eventos.OfType<DesembolsosBecaSuspendidosEvento>());

        db.ChangeTracker.Clear();
        Assert.Equal(suspensionId, await casos.HandleAsync(new ReanudarBecaCommand(
            becaId, "Reactivación autorizada por coordinación")));
        db.ChangeTracker.Clear();
        var reactivada = await new BecaRepository(db).ObtenerPorIdAsync(becaId);
        Assert.NotNull(reactivada);
        Assert.Equal(EstadoBeca.Activa, reactivada.Estado);
        Assert.Equal(EstadoSuspension.Levantada, Assert.Single(reactivada.Suspensiones).Estado);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToArrayAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));
        Assert.Single(outbox.Eventos.OfType<DesembolsosBecaReanudadosEvento>());
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            casos.HandleAsync(new ReanudarBecaCommand(
                becaId, "Reactivación autorizada por coordinación")));
        Assert.Single(outbox.Eventos.OfType<DesembolsosBecaReanudadosEvento>());
        Assert.Equal([TipoMovimientoPresupuestoPrograma.Suspension,
                TipoMovimientoPresupuestoPrograma.Reanudacion],
            movimientos.Registrados.Select(item => item.Tipo));
        Assert.All(movimientos.Registrados, item =>
        {
            Assert.Equal(1500m, item.Monto);
            Assert.False(string.IsNullOrWhiteSpace(item.ClaveIdempotencia));
        });
    }

    [Fact]
    public async Task ReconciliacionRepiteMismaClaveTrasAckRemotoYRollbackLocal()
    {
        Guid becaId;
        await using (var preparacion = _fixture.CrearContexto())
            (becaId, _) = await CrearBecaYCalendarioAsync(preparacion);

        var comando = new SuspenderBecaCommand(becaId, TipoSuspensionBeca.Manual,
            "Suspensión documentada", "Entregar constancia",
            new DateOnly(2026, 9, 1), null, true,
            "Suspensión autorizada por coordinación");
        var movimientos = new MovimientosPrueba();
        await using (var fallida = _fixture.CrearContexto())
        {
            var outbox = new OutboxPrueba { Fallar = true };
            var casos = CrearCasos(fallida, outbox: outbox, movimientos: movimientos,
                contexto: new ContextoPrueba { RolAutor = "DIRECCION", NombreAutor = "Dirección de prueba" });
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                casos.HandleAsync(comando));
        }

        Assert.Single(movimientos.Registrados);
        await using var recuperacion = _fixture.CrearContexto();
        var intenciones = new IntencionMovimientoFinancieroStore(recuperacion);
        var clave = movimientos.Registrados[0].ClaveIdempotencia;
        var pendiente = await intenciones.ObtenerAsync(clave);
        Assert.NotNull(pendiente);
        Assert.Equal(comando, pendiente.Suspension);
        Assert.Equal(EstadoBeca.Activa,
            (await recuperacion.Becas.SingleAsync(item => item.Id == becaId)).Estado);

        var recuperado = new OutboxPrueba();
        using var proveedor = new ServiceCollection()
            .AddSingleton(CrearCasos(recuperacion, outbox: recuperado, movimientos: movimientos))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(intenciones,
            proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        var decision = Assert.Single(recuperado.Decisiones);
        Assert.Equal(pendiente.Contexto.UsuarioAutorId, decision.UsuarioAutorId);
        Assert.Equal("DIRECCION", decision.RolAutor);
        Assert.Equal("Dirección de prueba", decision.NombreAutor);
        Assert.False(decision.OperacionCriticaConOtp);
        Assert.Equal(2, movimientos.Intentos.Count);
        Assert.All(movimientos.Intentos,
            movimiento => Assert.Equal(clave, movimiento.ClaveIdempotencia));
        Assert.Single(movimientos.Registrados);
        Assert.Equal(EstadoBeca.Suspendida,
            (await recuperacion.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.Null(await intenciones.ObtenerAsync(clave));
    }

    [Fact]
    public async Task ConciliaAmbasTransicionesPorAcuseSinDuplicarNiReabrirUnCicloResuelto()
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var intenciones = new IntencionMovimientoFinancieroStore(db);
        var movimientos = new MovimientosPrueba { FallarDespuesDeRegistrarSiguiente = true };
        var casos = CrearCasos(db, movimientos: movimientos);
        var suspender = new SuspenderBecaCommand(becaId, TipoSuspensionBeca.Manual,
            "Suspensión documentada", "Entregar constancia", new DateOnly(2026, 9, 1),
            null, true, "Suspensión autorizada por coordinación");

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => casos.HandleAsync(suspender));
        db.ChangeTracker.Clear();
        var suspension = Assert.Single(await intenciones.ObtenerPorBecaAsync(becaId));
        movimientos.Acuse = Acuse(suspension.Movimiento) with { HuellaPayload = new string('0', 64) };
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.ReconciliarTransicionAsync(suspension));
        db.ChangeTracker.Clear();
        Assert.Single(await intenciones.ObtenerPorBecaAsync(becaId));
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.SingleAsync(x => x.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(x => x.CalendarioDesembolsoId == calendarioId)
            .ToListAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));

        movimientos.Acuse = Acuse(suspension.Movimiento);
        var id = await casos.ReconciliarTransicionAsync(suspension);
        db.ChangeTracker.Clear();
        Assert.Single(movimientos.Intentos);
        Assert.Empty(await intenciones.ObtenerPorBecaAsync(becaId));
        Assert.Equal(EstadoBeca.Suspendida, (await db.Becas.SingleAsync(x => x.Id == becaId)).Estado);

        movimientos.FallarDespuesDeRegistrarSiguiente = true;
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => casos.HandleAsync(
            new ReanudarBecaCommand(becaId, "Reanudación autorizada por coordinación")));
        db.ChangeTracker.Clear();
        var reanudacion = Assert.Single(await intenciones.ObtenerPorBecaAsync(becaId));
        movimientos.Acuse = Acuse(reanudacion.Movimiento);
        Assert.Equal(id, await casos.ReconciliarTransicionAsync(reanudacion));
        db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            casos.ReconciliarTransicionAsync(suspension));
        Assert.Equal(2, movimientos.Intentos.Count);
        Assert.Empty(await intenciones.ObtenerPorBecaAsync(becaId));
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.SingleAsync(x => x.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(x => x.CalendarioDesembolsoId == calendarioId)
            .ToListAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));
    }

    private static ResultadoMovimientoPresupuesto Acuse(MovimientoPresupuestoPrograma movimiento)
        => new(Guid.CreateVersion7(), movimiento.ReferenciaId, movimiento.ClaveIdempotencia,
            "REGISTRADO", HuellaMovimientoPresupuesto.Calcular(movimiento), movimiento.ReservaId);

    [Fact]
    public async Task ElJobNoGuardaLaSuspensionSinAcuseAlResolverLaSiguienteBeca()
    {
        var movimientos = new MovimientosPrueba();
        for (var i = 0; i < 2; i++)
        {
            await using var db = _fixture.CrearContexto();
            var (becaId, _) = await CrearBecaYCalendarioAsync(db);
            movimientos.FallarDespuesDeRegistrarSiguiente = true;
            var casos = CrearCasos(db, movimientos: movimientos);
            await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
                casos.HandleAsync(new SuspenderBecaCommand(becaId, TipoSuspensionBeca.Manual,
                    "Suspensión documentada", "Entregar constancia", new DateOnly(2026, 9, 1),
                    null, true, "Suspensión autorizada por coordinación")));
        }

        var orden = movimientos.Registrados.OrderBy(m => m.ClaveIdempotencia, StringComparer.Ordinal).ToArray();
        movimientos.ClaveSinRespuesta = orden[0].ClaveIdempotencia;
        await using var verificacion = _fixture.CrearContexto();
        var store = new IntencionMovimientoFinancieroStore(verificacion);
        await using var proveedor = new ServiceCollection()
            .AddScoped(_ => _fixture.CrearContexto())
            .AddScoped(servicios => CrearCasos(
                servicios.GetRequiredService<Infrastructure.Adapters.Persistence.BecasDbContext>(),
                movimientos: movimientos))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        var primera = await verificacion.Becas.SingleAsync(x => x.Id == orden[0].BecaId);
        var segunda = await verificacion.Becas.SingleAsync(x => x.Id == orden[1].BecaId);
        Assert.Equal(EstadoBeca.Activa, primera.Estado);
        Assert.Single(await store.ObtenerPorBecaAsync(primera.Id));
        Assert.Equal(EstadoBeca.Suspendida, segunda.Estado);
        Assert.Empty(await store.ObtenerPorBecaAsync(segunda.Id));
        await store.EliminarAsync(orden[0].ClaveIdempotencia);
    }

    [Fact]
    public async Task SinMovimientoContableNoSuspendeNiConsumeOtpDeRevocacion()
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var movimientos = new MovimientosPrueba { Disponible = false };
        var otp = new OtpPrueba();
        var casos = CrearCasos(db, otp, movimientos: movimientos);

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new SuspenderBecaCommand(becaId,
                TipoSuspensionBeca.Manual, "Suspensión documentada",
                "Entregar constancia", new DateOnly(2026, 9, 1), null, true,
                "Suspensión autorizada por coordinación")));
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(becaId,
                "Revocación documentada por coordinación", "123456")));

        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Activa,
            (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToArrayAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));
        Assert.Null(otp.UltimaOperacion);
        Assert.Empty(movimientos.Registrados);
    }

    [Theory]
    [InlineData(EstadoConciliacionOtp.Consumido)]
    [InlineData(EstadoConciliacionOtp.Expirado)]
    [InlineData(EstadoConciliacionOtp.Bloqueado)]
    public async Task JobConciliaOtpAmbiguoSinReenviarloYExigeVinculacion(EstadoConciliacionOtp estado)
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var otp = new OtpPrueba { PerderRespuesta = true };
        var movimientos = new MovimientosPrueba();
        var outbox = new OutboxPrueba();
        var autor = new ContextoPrueba { RolAutor = "DIRECCION", NombreAutor = "Dirección de prueba" };
        var casos = CrearCasos(db, otp, outbox, movimientos: movimientos, contexto: autor);
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(becaId,
                "Revocación documentada por dirección", "123456")));
        var store = new IntencionMovimientoFinancieroStore(db);
        var pendiente = Assert.Single(await store.ObtenerPorBecaAsync(becaId));
        var revocacion = Assert.IsType<IntencionRevocacionBeca>(pendiente.Revocacion);
        Assert.True(revocacion.OtpIntentado);
        Assert.False(revocacion.OtpConsumido);
        Assert.Null(revocacion.Recibo);
        Assert.Equal(1, otp.Consultas);

        await using var proveedor = new ServiceCollection()
            .AddScoped(_ => _fixture.CrearContexto())
            .AddScoped(servicios => CrearCasos(
                servicios.GetRequiredService<Infrastructure.Adapters.Persistence.BecasDbContext>(),
                otp, outbox, movimientos: movimientos))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        var consumido = estado == EstadoConciliacionOtp.Consumido;
        var respuesta = new ResultadoConsultaConsumoOtp(estado,
            consumido ? Guid.CreateVersion7() : null, revocacion.AutorizacionOtpId,
            revocacion.ClaveIdempotencia, revocacion.HuellaVinculacion,
            consumido ? DateTimeOffset.UtcNow : null);
        otp.Respuesta = respuesta with { HuellaVinculacion = new string('0', 64) };
        await job.Ejecutar();

        Assert.Equal(2, otp.Consultas);
        Assert.Single(await store.ObtenerPorBecaAsync(becaId));
        Assert.Empty(movimientos.Intentos);
        Assert.Empty(outbox.Eventos);
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.AsNoTracking().SingleAsync(x => x.Id == becaId)).Estado);

        otp.Respuesta = respuesta;
        await job.Ejecutar();
        await job.Ejecutar();
        Assert.Empty(await store.ObtenerPorBecaAsync(becaId));
        Assert.Equal(1, otp.Consumos);
        Assert.Equal(3, otp.Consultas);
        Assert.Equal(consumido ? EstadoBeca.Revocada : EstadoBeca.Activa,
            (await db.Becas.AsNoTracking().SingleAsync(x => x.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.AsNoTracking().Where(x => x.CalendarioDesembolsoId == calendarioId)
            .ToListAsync(), cuota => Assert.Equal(consumido ? EstadoDesembolso.Cancelado
                : EstadoDesembolso.Programado, cuota.Estado));
        if (consumido)
        {
            Assert.Equal(pendiente.Movimiento, Assert.Single(movimientos.Intentos));
            Assert.Single(outbox.Eventos.OfType<BecaRevocadaDefinitivamenteEvento>());
            var decision = Assert.Single(outbox.Decisiones);
            Assert.Equal(autor.UsuarioId, decision.UsuarioAutorId);
            Assert.Equal(autor.RolAutor, decision.RolAutor);
            Assert.Equal(autor.NombreAutor, decision.NombreAutor);
            Assert.True(decision.OperacionCriticaConOtp);
        }
        else
        {
            Assert.Empty(movimientos.Intentos);
            Assert.Empty(outbox.Eventos);
            Assert.Empty(outbox.Decisiones);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecuperaRevocacionTrasAckInciertoConLaMismaClaveSinReconsumirOtp(bool existeAcuse)
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var otp = new OtpPrueba();
        var movimientos = new MovimientosPrueba { FallarDespuesDeRegistrarSiguiente = true };
        var casos = CrearCasos(db, otp, movimientos: movimientos);

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(becaId,
                "Revocación documentada por coordinación", "123456")));

        var clave = Assert.Single(movimientos.Intentos).ClaveIdempotencia;
        var store = new IntencionMovimientoFinancieroStore(db);
        var pendiente = await store.ObtenerAsync(clave);
        Assert.NotNull(pendiente);
        var revocacionPendiente = Assert.IsType<IntencionRevocacionBeca>(pendiente.Revocacion);
        Assert.True(revocacionPendiente.OtpConsumido);
        Assert.Equal("Revocación documentada por coordinación",
            revocacionPendiente.Justificacion);
        Assert.Equal(1, otp.Consumos);
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Activa,
            (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item =>
                item.CalendarioDesembolsoId == calendarioId).ToArrayAsync(),
            cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));

        db.ChangeTracker.Clear();
        using var proveedor = new ServiceCollection()
            .AddSingleton(CrearCasos(db, otp, movimientos: movimientos))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        movimientos.Acuse = Acuse(pendiente.Movimiento) with { HuellaPayload = new string('0', 64) };
        await job.Ejecutar();
        db.ChangeTracker.Clear();
        Assert.NotNull(await store.ObtenerAsync(clave));
        Assert.Single(movimientos.Intentos);
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToListAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));

        db.ChangeTracker.Clear();
        movimientos.Acuse = existeAcuse ? Acuse(pendiente.Movimiento) : null;
        await job.Ejecutar();
        Assert.Equal(existeAcuse ? 1 : 2, movimientos.Intentos.Count);
        Assert.All(movimientos.Intentos, intento => Assert.Equal(pendiente.Movimiento, intento));
        Assert.Single(movimientos.Registrados);
        Assert.Equal(1, otp.Consumos);
        Assert.Null(await store.ObtenerAsync(clave));
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Revocada,
            (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item =>
                item.CalendarioDesembolsoId == calendarioId).ToArrayAsync(),
            cuota => Assert.Equal(EstadoDesembolso.Cancelado, cuota.Estado));
    }

    [Fact]
    public async Task SinMovimientoContableNoReanudaLaBecaSuspendida()
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, movimientos: movimientos);
        await casos.HandleAsync(new SuspenderBecaCommand(becaId,
            TipoSuspensionBeca.Manual, "Suspensión documentada",
            "Entregar constancia", new DateOnly(2026, 9, 1), null, true,
            "Suspensión autorizada por coordinación"));
        movimientos.Disponible = false;
        db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new ReanudarBecaCommand(becaId,
                "Reactivación autorizada por coordinación")));

        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Suspendida,
            (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToArrayAsync(), cuota => Assert.Equal(EstadoDesembolso.Suspendido, cuota.Estado));
    }

    [Fact]
    public async Task SuspensionAcademicaExigeSuCasoDeUsoPropietario()
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, _) = await CrearBecaYCalendarioAsync(db);
        var casos = CrearCasos(db);

        await Assert.ThrowsAsync<OperacionNoPermitidaException>(() => casos.HandleAsync(
            new SuspenderBecaCommand(becaId, TipoSuspensionBeca.IncumplimientoAcademico,
                "Incumplimiento académico", "Entregar reporte académico",
                new DateOnly(2026, 9, 1), null, true,
                "Suspensión solicitada por coordinación")));
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
    }

    [Theory]
    [InlineData("OTP_EXPIRADO")]
    [InlineData("OTP_BLOQUEADO")]
    [InlineData("OTP_INVALIDO")]
    public async Task OtpRechazadoNoRevocaNiCancelaCuotas(string codigoError)
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var otp = new OtpPrueba(codigoError);
        var outbox = new OutboxPrueba();
        var casos = CrearCasos(db, otp, outbox);

        await Assert.ThrowsAsync<OperacionNoPermitidaException>(() => casos.HandleAsync(
            new RevocarBecaDefinitivamenteCommand(becaId,
                "Revocación documentada por coordinación", "123456")));

        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Activa, (await db.Becas.SingleAsync(item => item.Id == becaId)).Estado);
        Assert.All(await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .ToArrayAsync(), cuota => Assert.Equal(EstadoDesembolso.Programado, cuota.Estado));
        Assert.Equal(TipoOperacionOTP.RevocarBeca, otp.UltimaOperacion);
        Assert.Empty(outbox.Eventos);
    }

    [Fact]
    public async Task RevocacionCancelaFuturasSinAlterarPagoConfirmado()
    {
        await using var db = _fixture.CrearContexto();
        var (becaId, calendarioId) = await CrearBecaYCalendarioAsync(db);
        var beca = await new BecaRepository(db).ObtenerPorIdAsync(becaId);
        var calendario = await new CalendarioDesembolsoRepository(db).ObtenerPorIdAsync(calendarioId);
        Assert.NotNull(beca);
        Assert.NotNull(calendario);
        var contexto = DatosPrueba.CrearContextoOperacion();
        calendario.RegistrarEjecucion(1, 100m, new DateOnly(2026, 9, 1),
            DestinatarioPago.Institucion, null,
            "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
            MetodoPago.TransferenciaBancaria, "REF-REV", contexto);
        calendario.Confirmar(1, Guid.CreateVersion7(), contexto);
        beca.RegistrarDesembolsoConfirmado(100m, contexto);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var otp = new OtpPrueba();
        var outbox = new OutboxPrueba();
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, otp, outbox, movimientos: movimientos);
        await casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(becaId,
            "Revocación documentada por coordinación", "123456"));

        db.ChangeTracker.Clear();
        var revocada = await db.Becas.SingleAsync(item => item.Id == becaId);
        Assert.Equal(EstadoBeca.Revocada, revocada.Estado);
        Assert.Equal(0m, revocada.MontoComprometidoPeriodoActual);
        Assert.Equal(100m, revocada.MontoDesembolsadoPeriodoActual);
        var movimiento = Assert.Single(movimientos.Intentos);
        Assert.Equal(TipoMovimientoPresupuestoPrograma.Revocacion, movimiento.Tipo);
        Assert.Equal(1400m, movimiento.Monto);
        var cuotas = await db.Desembolsos.Where(item => item.CalendarioDesembolsoId == calendarioId)
            .OrderBy(item => item.NumeroCuota).ToArrayAsync();
        Assert.Equal(EstadoDesembolso.PagadoConfirmado, cuotas[0].Estado);
        Assert.Equal(EstadoDesembolso.Cancelado, cuotas[1].Estado);
        Assert.Single(outbox.Eventos.OfType<DesembolsoCanceladoEvento>());
        Assert.Single(outbox.Eventos.OfType<BecaRevocadaDefinitivamenteEvento>());
        Assert.Equal(TipoOperacionOTP.RevocarBeca, otp.UltimaOperacion);
        Assert.Equal("BECA", otp.UltimoRecursoTipo);
        Assert.Equal(becaId, otp.UltimoRecursoId);
    }

    [Fact]
    public async Task RevocacionOtorgadaNoConsumeOtpConAceptacionPendiente()
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = Ascenso.Becas.Domain.Otorgamiento.Agregados.Beca.CrearOtorgada(
            datos, contexto);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos), contexto);
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var fecha = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        var plan = new PlanDesembolsoPrograma(datos.ProgramaBecaId,
            datos.PeriodoOtorgamientoId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]);
        await new IntencionAceptacionOfertaStore(db).GuardarAsync(
            new IntencionAceptacionOferta(oferta.Id, beca.Id,
                beca.ProgramaBecaId, oferta.ReservaPresupuestoId, plan, contexto));

        var otp = new OtpPrueba();
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, otp, movimientos: movimientos);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(beca.Id,
                "Revocación documentada por coordinación", "123456")));
        Assert.Null(otp.UltimaOperacion);
        Assert.Empty(movimientos.Registrados);
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Otorgada,
            (await db.Becas.SingleAsync(item => item.Id == beca.Id)).Estado);
    }

    [Theory]
    [InlineData(null, 3000)]
    [InlineData(1500, 1500)]
    public async Task RevocacionDeOfertaRecuperaSoloElAcuseDeSuReservaSinRepetirOtp(
        int? montoInicial, int montoEsperado)
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = Ascenso.Becas.Domain.Otorgamiento.Agregados.Beca.CrearOtorgada(datos, contexto);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            MontoReservadoInicial = montoInicial
        }, contexto);
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var otp = new OtpPrueba();
        var movimientos = new MovimientosPrueba { FallarDespuesDeRegistrarSiguiente = true };
        var casos = CrearCasos(db, otp, movimientos: movimientos);
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(beca.Id,
                "Revocación documentada por coordinación", "123456")));

        var movimiento = Assert.Single(movimientos.Intentos);
        Assert.Equal(beca.Id, movimiento.BecaId);
        Assert.Equal(oferta.Id, movimiento.ReferenciaId);
        Assert.Equal(oferta.ReservaPresupuestoId, movimiento.ReservaId);
        Assert.Equal(montoEsperado, movimiento.Monto);

        await using var recuperacion = _fixture.CrearContexto();
        var store = new IntencionMovimientoFinancieroStore(recuperacion);
        var aceptaciones = new IntencionAceptacionOfertaStore(recuperacion);
        Assert.True(await aceptaciones.TieneMovimientoPendienteAsync(beca.Id));
        var pendiente = await store.ObtenerAsync(movimiento.ClaveIdempotencia);
        Assert.NotNull(pendiente);
        var reconciliador = CrearCasos(recuperacion, otp, movimientos: movimientos);
        movimientos.Acuse = Acuse(movimiento) with { ReservaId = Guid.CreateVersion7() };
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            reconciliador.ReconciliarRevocacionAsync(pendiente));
        recuperacion.ChangeTracker.Clear();
        Assert.Equal(EstadoBeca.Otorgada, (await recuperacion.Becas.AsNoTracking()
            .SingleAsync(b => b.Id == beca.Id)).Estado);

        movimientos.Acuse = Acuse(movimiento);
        await reconciliador.ReconciliarRevocacionAsync(pendiente);
        await reconciliador.ReconciliarRevocacionAsync(pendiente);

        Assert.Single(movimientos.Intentos);
        Assert.Equal(1, otp.Consumos);
        Assert.False(await aceptaciones.TieneMovimientoPendienteAsync(beca.Id));
        Assert.Equal(EstadoBeca.Revocada, (await recuperacion.Becas.AsNoTracking()
            .SingleAsync(b => b.Id == beca.Id)).Estado);
    }

    [Fact]
    public async Task RevocarOtorgadaCierraOfertaYCancelaJobTrasConfirmar()
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = Ascenso.Becas.Domain.Otorgamiento.Agregados.Beca.CrearOtorgada(
            datos, DatosPrueba.CrearContextoOperacion());
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var programador = new ProgramadorPrueba();
        var casos = CrearCasos(db, programador: programador);
        await casos.HandleAsync(new RevocarBecaDefinitivamenteCommand(beca.Id,
            "Revocación documentada por coordinación", "123456"));

        db.ChangeTracker.Clear();
        var cerrada = await new BecaRepository(db).ObtenerPorIdAsync(beca.Id);
        Assert.NotNull(cerrada);
        Assert.Equal(EstadoBeca.Revocada, cerrada.Estado);
        Assert.Equal(EstadoOferta.AnuladaPorCoordinacion, cerrada.Oferta!.Estado);
        Assert.Equal(TipoCierreBeca.RevocacionDefinitiva, cerrada.TipoCierre);
        Assert.Equal(oferta.ReferenciaJobExpiracionHangfireId, programador.UltimaCancelacion);
    }

    internal static async Task<(Guid BecaId, Guid CalendarioId)> CrearBecaYCalendarioAsync(
        Infrastructure.Adapters.Persistence.BecasDbContext db)
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var inicio = new DateOnly(2026, 9, 1);
        var calendario = CalendarioDesembolso.Programar(beca.Id, beca.PeriodoVigenteActualId,
            FrecuenciaDesembolso.Mensual, DestinatarioPago.Institucion, 200m,
            inicio, inicio.AddMonths(1),
            [new CuotaProgramada(1, inicio, 100m),
                new CuotaProgramada(2, inicio.AddMonths(1), 100m)],
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        db.CalendariosDesembolso.Add(calendario);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return (beca.Id, calendario.Id);
    }

    internal static CasosUsoCicloVidaBeca CrearCasos(
        Infrastructure.Adapters.Persistence.BecasDbContext db,
        IOtpClient? otp = null,
        IOutboxBeca? outbox = null,
        IProgramadorExpiracionOfertas? programador = null,
        IMovimientoPresupuestoPrograma? movimientos = null,
        IContextoOperacionActual? contexto = null)
        => new(new BecaRepository(db), new CalendarioDesembolsoRepository(db),
            new UnidadDeTrabajo(db), contexto ?? new ContextoPrueba(), new RelojPrueba(),
            otp ?? new OtpPrueba(), outbox ?? new OutboxPrueba(),
            programador ?? new ProgramadorPrueba(), NullLogger<CasosUsoCicloVidaBeca>.Instance,
            movimientos ?? new MovimientosPrueba(),
            new IntencionAceptacionOfertaStore(db),
            new IntencionMovimientoFinancieroStore(db));

    private sealed class MovimientosPrueba : IMovimientoPresupuestoPrograma
    {
        private readonly HashSet<string> _clavesPersistidas = [];
        public ResultadoMovimientoPresupuesto? Acuse { get; set; }
        public string? ClaveSinRespuesta { get; set; }
        public bool Disponible { get; set; } = true;
        public bool FallarDespuesDeRegistrarSiguiente { get; set; }
        public List<MovimientoPresupuestoPrograma> Registrados { get; } = [];
        public List<MovimientoPresupuestoPrograma> Intentos { get; } = [];

        public Task AsegurarDisponibleAsync(CancellationToken cancellationToken = default)
            => Disponible ? Task.CompletedTask
                : throw new DependenciaNoDisponibleException("MS-PRG: movimientos-presupuesto");

        public Task RegistrarAsync(MovimientoPresupuestoPrograma movimiento,
            CancellationToken cancellationToken = default)
        {
            Intentos.Add(movimiento);
            if (_clavesPersistidas.Add(movimiento.ClaveIdempotencia))
                Registrados.Add(movimiento);
            if (FallarDespuesDeRegistrarSiguiente)
            {
                FallarDespuesDeRegistrarSiguiente = false;
                throw new DependenciaNoDisponibleException("MS-PRG: ACK perdido");
            }
            return Task.CompletedTask;
        }

        public Task<ResultadoMovimientoPresupuesto?> ConsultarAsync(Guid programaBecaId,
            string claveIdempotencia, CancellationToken cancellationToken = default)
        {
            if (claveIdempotencia == ClaveSinRespuesta)
                throw new DependenciaNoDisponibleException("MS-PRG: consulta pendiente");
            if (Acuse is not null)
            {
                Assert.Equal(Acuse.ClaveIdempotencia, claveIdempotencia);
                Assert.Contains(Registrados, m => m.ProgramaBecaId == programaBecaId
                    && m.ClaveIdempotencia == claveIdempotencia);
            }
            return Task.FromResult(Acuse);
        }
    }

    private sealed class ContextoPrueba : IContextoOperacionActual
    {
        public Guid? UsuarioId { get; } = Guid.CreateVersion7();
        public string CorrelationId { get; } = Guid.CreateVersion7().ToString("D");
        public string? RolAutor { get; init; }
        public string? NombreAutor { get; init; }
        public string? DireccionIp => null;
        public Guid? AutorizacionOtpId { get; } = Guid.CreateVersion7();
    }

    private sealed class RelojPrueba : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class OtpPrueba(string? codigoError = null) : IOtpClient
    {
        public int Consumos { get; private set; }
        public int Consultas { get; private set; }
        public bool PerderRespuesta { get; init; }
        public ResultadoConsultaConsumoOtp Respuesta { get; set; } = new(EstadoConciliacionOtp.Pendiente);
        public TipoOperacionOTP? UltimaOperacion { get; private set; }
        public string? UltimoRecursoTipo { get; private set; }
        public Guid? UltimoRecursoId { get; private set; }

        public Task<ResultadoConsumoOtp> ConsumirAsync(Guid autorizacionOtpId,
            Guid usuarioId, TipoOperacionOTP operacion, string recursoTipo,
            Guid recursoId, string huellaPayload, string codigo,
            CancellationToken cancellationToken = default)
        {
            Consumos++;
            UltimaOperacion = operacion;
            UltimoRecursoTipo = recursoTipo;
            UltimoRecursoId = recursoId;
            if (PerderRespuesta)
                throw new DependenciaNoDisponibleException("MS-PLT");
            if (codigoError is not null)
                return Task.FromResult(new ResultadoConsumoOtp(false, codigoError));
            var huella = CalculadorHuellaVinculacionOtp.Calcular(
                autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, huellaPayload);
            return Task.FromResult(new ResultadoConsumoOtp(true, null, Guid.CreateVersion7(),
                autorizacionOtpId, $"otp-{autorizacionOtpId:N}", huella,
                DateTimeOffset.UtcNow));
        }

        public Task<ResultadoConsultaConsumoOtp> ConsultarConsumoAsync(Guid autorizacionOtpId,
            Guid usuarioId, TipoOperacionOTP operacion, string recursoTipo, Guid recursoId,
            string huellaPayload, CancellationToken cancellationToken = default)
        {
            Consultas++;
            return Task.FromResult(Respuesta);
        }
    }

    private sealed class OutboxPrueba : IOutboxBeca
    {
        public bool Fallar { get; set; }
        public List<IDomainEvent> Eventos { get; } = [];
        public List<DecisionAuditable> Decisiones { get; } = [];

        public Task EncolarMensajeAsync<TMensaje>(TMensaje mensaje,
            CancellationToken cancellationToken = default) where TMensaje : class
        {
            if (mensaje is EventoIntegracion<DecisionAuditable> decision)
                Decisiones.Add(decision.Payload);
            return Task.CompletedTask;
        }

        public Task EncolarAsync(IDomainEvent evento, int aggregateVersion = 0,
            CancellationToken cancellationToken = default)
        {
            if (Fallar)
                throw new InvalidOperationException("Fallo local después del movimiento remoto.");
            Eventos.Add(evento);
            return Task.CompletedTask;
        }
    }

    private sealed class ProgramadorPrueba : IProgramadorExpiracionOfertas
    {
        public string? UltimaCancelacion { get; private set; }

        public Task<string> ProgramarAsync(Guid ofertaId, DateTimeOffset fechaVencimiento,
            CancellationToken cancellationToken = default)
            => Task.FromResult("job-prueba");

        public Task<bool> CancelarAsync(string referenciaJob,
            CancellationToken cancellationToken = default)
        {
            UltimaCancelacion = referenciaJob;
            return Task.FromResult(true);
        }
    }
}
