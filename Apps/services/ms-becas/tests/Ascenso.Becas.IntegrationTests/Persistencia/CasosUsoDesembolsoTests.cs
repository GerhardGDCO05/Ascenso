using System.Security.Cryptography;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Desembolsos;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.UnidadDeTrabajo;
using Ascenso.Becas.Infrastructure.Adapters.Seguridad;
using Ascenso.Becas.Infrastructure.Adapters.Trabajos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class CasosUsoDesembolsoTests
{
    private readonly PostgreSqlFixture _fixture;

    public CasosUsoDesembolsoTests(PostgreSqlFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ProgramacionManualExigePlanOficialSinPersistirDiscrepancias()
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var fecha = new DateOnly(2026, 9, 1);
        var solicitud = new ProgramarCalendarioDesembolsoCommand(beca.Id, beca.PeriodoVigenteActualId,
            FrecuenciaDesembolso.Mensual, DestinatarioPago.Institucion, beca.Oferta!.MontoOfertaPorPeriodo,
            fecha, fecha, [new CuotaProgramada(1, fecha, 100m)]);
        var outbox = new OutboxPrueba();
        var sinPlan = CrearCasos(db, outbox: outbox, planes:
            new Infrastructure.Adapters.Clientes.PlanDesembolsoProgramaNoDisponible());
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => sinPlan.HandleAsync(solicitud));
        var casos = CrearCasos(db, outbox: outbox);
        foreach (var distinta in new[]
        {
            solicitud with { MontoMaximoAprobadoPeriodo = 700m },
            solicitud with { Frecuencia = FrecuenciaDesembolso.Semestral },
            solicitud with { Destinatario = DestinatarioPago.Becario },
            solicitud with { FechaInicio = fecha.AddDays(-1) },
            solicitud with { FechaFin = fecha.AddDays(1) },
            solicitud with { Cuotas = [new CuotaProgramada(1, fecha, 99m)] },
            solicitud with { Cuotas = [new CuotaProgramada(1, fecha, 50m), new CuotaProgramada(2, fecha, 50m)] }
        })
            await Assert.ThrowsAsync<ConflictoOperacionException>(() => casos.HandleAsync(distinta));

        Assert.False(await db.CalendariosDesembolso.AnyAsync(c => c.BecaId == beca.Id));
        Assert.Equal(0, outbox.Encolados);
        await casos.HandleAsync(solicitud);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() => casos.HandleAsync(solicitud));
        Assert.Single(await db.CalendariosDesembolso.Where(c => c.BecaId == beca.Id).ToListAsync());
        Assert.Equal(1, outbox.Encolados);
    }

    [Fact]
    public async Task ProgramaEjecutaFallaResuelveYReintentaSinPerderLaCuotaAnterior()
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = DatosPrueba.CrearBecaActiva(datos, DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var casos = CrearCasos(db);
        var fecha = new DateOnly(2026, 9, 1);

        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        Assert.Single(await casos.HandleAsync(new ObtenerCalendarioDesembolsosQuery(beca.Id)));

        var ejecutado = await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(
            calendarioId, 1, 100m, fecha, DestinatarioPago.Institucion, null,
            "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
            MetodoPago.TransferenciaBancaria, "REF-1"));
        Assert.Equal("EN_PROCESO", ejecutado.Estado);
        var incidenciaId = await casos.HandleAsync(new RegistrarIncidenciaDesembolsoCommand(
            calendarioId, 1, EstadoDesembolso.Fallido, "Rechazo",
            "El banco rechazó el abono"));
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            casos.HandleAsync(new ReintentarDesembolsoCommand(calendarioId, 1)));
        await casos.HandleAsync(new ResolverIncidenciaDesembolsoCommand(calendarioId, 1, incidenciaId));
        var reintento = await casos.HandleAsync(new ReintentarDesembolsoCommand(calendarioId, 1));
        Assert.Equal(ejecutado.Id, reintento.DesembolsoOrigenReintentoId);
        Assert.Equal("PROGRAMADO", reintento.Estado);
        Assert.Equal(2, (await casos.HandleAsync(new ObtenerDesembolsosQuery(calendarioId))).Count);
        Assert.Single(await casos.HandleAsync(new ObtenerDesembolsosQuery(calendarioId, 2, 1)));

        db.ChangeTracker.Clear();
        Assert.Equal(2, await db.Desembolsos.CountAsync(item =>
            item.CalendarioDesembolsoId == calendarioId && item.NumeroCuota == 1));
    }

    [Fact]
    public async Task RechazaUnCalendarioQueSuperaLaOferta()
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = DatosPrueba.CrearBecaActiva(datos, DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var casos = CrearCasos(db);
        var fecha = new DateOnly(2026, 9, 1);

        var error = await Assert.ThrowsAsync<ExcedeOfertaException>(() => casos.HandleAsync(
            new ProgramarCalendarioDesembolsoCommand(beca.Id, beca.PeriodoVigenteActualId,
                FrecuenciaDesembolso.Mensual, DestinatarioPago.Becario, 1501m,
                fecha, fecha, [new CuotaProgramada(1, fecha, 1501m)])));
        Assert.Equal(ExcedeOfertaException.CodigoError, error.Codigo);
    }

    [Fact]
    public async Task ProgramaCalendarioDeSucesoraSinOfertaConSuMontoAprobado()
    {
        await using var db = _fixture.CrearContexto();
        var anterior = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var contexto = DatosPrueba.CrearContextoOperacion();
        anterior.IniciarRenovacion(contexto);
        var periodoNuevo = Guid.CreateVersion7();
        var sucesora = anterior.CrearSucesoraPorRenovacion(new DatosBecaSucesora(
            periodoNuevo, Guid.CreateVersion7(), 1600m, Guid.CreateVersion7(),
            new PoliticaCobertura(TipoCobertura.Parcial, 60m, 0m, "USD"),
            anterior.Oferta!.CondicionesSnapshot, false, false,
            DatosPrueba.NuevoCodigoBeca(), null,
            "Programa del nuevo periodo", true), contexto);
        anterior.Renovar(new ContextoOperacion(contexto.UsuarioAutorId,
            contexto.CorrelacionId, contexto.Fecha,
            "Renovación aprobada con reserva confirmada."));
        db.Becas.AddRange(anterior, sucesora);
        await db.SaveChangesAsync();
        var casos = CrearCasos(db, planes: new PlanPrueba(DestinatarioPago.Becario, 1600m));
        var fecha = new DateOnly(2026, 9, 1);

        var calendarioId = await casos.HandleAsync(
            new ProgramarCalendarioDesembolsoCommand(sucesora.Id,
                periodoNuevo, FrecuenciaDesembolso.Mensual,
                DestinatarioPago.Becario, 1600m, fecha, fecha,
                [new CuotaProgramada(1, fecha, 1600m)]));
        var error = await Assert.ThrowsAsync<ExcedeOfertaException>(() =>
            casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
                sucesora.Id, periodoNuevo, FrecuenciaDesembolso.Mensual,
                DestinatarioPago.Becario, 1601m, fecha, fecha,
                [new CuotaProgramada(1, fecha, 1601m)])));

        Assert.NotEqual(Guid.Empty, calendarioId);
        Assert.Equal(ExcedeOfertaException.CodigoError, error.Codigo);
    }

    [Fact]
    public async Task ActualizaDatosPagoYConfirmaDesembolsoConAutorizacion()
    {
        await using var db = _fixture.CrearContexto();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = DatosPrueba.CrearBecaActiva(datos, DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, movimientos: movimientos, planes: new PlanPrueba(DestinatarioPago.Becario));
        var fecha = new DateOnly(2026, 9, 1);
        var cuentaId = await casos.HandleAsync(new ActualizarDatosPagoBecarioCommand(
            beca.Id, "Banco", "0102", TipoCuentaBancaria.Ahorro,
            "01020000000000000001", "V1234567", "123456"));
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        var cuenta = await db.DatosPagoBecarios.SingleAsync(item => item.Id == cuentaId);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() => casos.HandleAsync(
            new RegistrarEjecucionDesembolsoCommand(calendarioId, 1, 100m, fecha,
                DestinatarioPago.Becario, Guid.NewGuid(), string.Empty,
                MetodoPago.TransferenciaBancaria, "REF-FALSA")));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(
            calendarioId, 1, 100m, fecha, DestinatarioPago.Becario, cuentaId,
            string.Empty,
            MetodoPago.TransferenciaBancaria, "REF-OK"));
        var confirmado = await casos.HandleAsync(new ConfirmarDesembolsoCommand(
            calendarioId, 1, "123456"));

        Assert.Equal("PAGADO_CONFIRMADO", confirmado.Estado);
        var movimiento = Assert.Single(movimientos.Registrados);
        Assert.Equal(TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado,
            movimiento.Tipo);
        Assert.Equal(100m, movimiento.Monto);
        Assert.Equal($"desembolso-confirmado-{confirmado.Id:N}",
            movimiento.ClaveIdempotencia);
        db.ChangeTracker.Clear();
        var becaActualizada = await db.Becas.SingleAsync(item => item.Id == beca.Id);
        Assert.Equal(1400m, becaActualizada.MontoComprometidoPeriodoActual);
        Assert.Equal(100m, becaActualizada.MontoDesembolsadoPeriodoActual);
        Assert.NotNull((await db.Desembolsos.SingleAsync(item => item.Id == confirmado.Id))
            .AutorizacionOtpConfirmacionId);
        Assert.Equal(cuenta.NumeroCuentaCifradoAesGcm,
            (await db.Desembolsos.SingleAsync(item => item.Id == confirmado.Id))
                .CuentaBancariaDestinoSnapshot);
        Assert.DoesNotContain("01020000000000000001", cuenta.NumeroCuentaCifradoAesGcm,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuspensionPendienteImpideEjecutarYLaSuspendidaImpideReintentar()
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var casos = CrearCasos(db);
        var inicio = new DateOnly(2026, 9, 1);
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, inicio, inicio,
            [new CuotaProgramada(1, inicio, 100m)]));
        var ejecutar = new RegistrarEjecucionDesembolsoCommand(calendarioId, 1, 100m, inicio,
            DestinatarioPago.Institucion, null, "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
            MetodoPago.TransferenciaBancaria, "REF-SUSPENSION");
        var movimiento = new MovimientoPresupuestoPrograma(beca.ProgramaBecaId, beca.Id,
            beca.PeriodoVigenteActualId, beca.Id, TipoMovimientoPresupuestoPrograma.Suspension,
            beca.MontoComprometidoPeriodoActual, $"suspension-{beca.Id:N}-{beca.Version}");
        var suspension = new SuspenderBecaCommand(beca.Id, TipoSuspensionBeca.Manual,
            "Suspensión documentada", "Entregar constancia", inicio, null, true,
            "Suspensión autorizada por coordinación");
        var store = new IntencionMovimientoFinancieroStore(db);
        await store.GuardarAsync(new IntencionMovimientoFinanciero(movimiento, suspension,
            null, DatosPrueba.CrearContextoOperacion()));
        await Assert.ThrowsAsync<ConflictoOperacionException>(() => casos.HandleAsync(ejecutar));
        await store.EliminarAsync(movimiento.ClaveIdempotencia);

        await casos.HandleAsync(ejecutar);
        var incidencia = await casos.HandleAsync(new RegistrarIncidenciaDesembolsoCommand(
            calendarioId, 1, EstadoDesembolso.Fallido, "Rechazo", "El banco rechazó el abono"));
        await casos.HandleAsync(new ResolverIncidenciaDesembolsoCommand(calendarioId, 1, incidencia));
        beca.Suspender(suspension.Tipo, suspension.Motivo, suspension.RequisitosParaReanudar,
            inicio, null, true, new ContextoOperacion(Guid.CreateVersion7(), Guid.CreateVersion7(),
                DateTimeOffset.UtcNow, suspension.Justificacion));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            casos.HandleAsync(new ReintentarDesembolsoCommand(calendarioId, 1)));
        Assert.Equal(EstadoDesembolso.Fallido,
            (await db.Desembolsos.SingleAsync(x => x.CalendarioDesembolsoId == calendarioId)).Estado);
    }

    [Fact]
    public async Task SinCuentaInstitucionalOficialNoAceptaSnapshotDelRequest()
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var casos = CrearCasos(db, cuentaInstitucional:
            new CuentaInstitucionalPrueba { Snapshot = null });
        var fecha = new DateOnly(2026, 9, 1);
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));

        await Assert.ThrowsAsync<ConfiguracionProgramaNoDisponibleException>(() =>
            casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId,
                1, 100m, fecha, DestinatarioPago.Institucion, null,
                "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
                MetodoPago.TransferenciaBancaria, "REF-NO-OFICIAL")));

        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.Programado,
            (await db.Desembolsos.SingleAsync(item => item.CalendarioDesembolsoId == calendarioId)).Estado);
    }

    [Fact]
    public async Task SinMovimientoContableNoConsumeOtpNiConfirmaDesembolso()
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var otp = new OtpPrueba();
        var movimientos = new MovimientosPrueba { Disponible = false };
        var casos = CrearCasos(db, otp, movimientos);
        var fecha = new DateOnly(2026, 9, 1);
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId,
            1, 100m, fecha, DestinatarioPago.Institucion, null, string.Empty,
            MetodoPago.TransferenciaBancaria, "REF-SIN-MOVIMIENTO"));

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new ConfirmarDesembolsoCommand(calendarioId, 1, "123456")));

        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await db.Desembolsos.SingleAsync(item => item.CalendarioDesembolsoId == calendarioId)).Estado);
        Assert.Equal(1500m,
            (await db.Becas.SingleAsync(item => item.Id == beca.Id)).MontoComprometidoPeriodoActual);
        Assert.Equal(0, otp.Consumos);
        Assert.Empty(movimientos.Registrados);
        var cuota = await db.Desembolsos.SingleAsync(item =>
            item.CalendarioDesembolsoId == calendarioId);
        Assert.Null(await new IntencionMovimientoFinancieroStore(db).ObtenerAsync(
            $"desembolso-confirmado-{cuota.Id:N}"));
    }

    [Theory]
    [InlineData(EstadoConciliacionOtp.Expirado, true)]
    [InlineData(EstadoConciliacionOtp.Bloqueado, true)]
    [InlineData(EstadoConciliacionOtp.Expirado, false)]
    [InlineData(EstadoConciliacionOtp.Bloqueado, false)]
    public async Task SoloLiberaLaIntencionConRechazoDefinitivoVinculado(
        EstadoConciliacionOtp estado, bool vinculacionCorrecta)
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var otp = new OtpPrueba
        {
            AntesDeConsumir = () => throw new DependenciaNoDisponibleException("MS-PLT")
        };
        var movimientos = new MovimientosPrueba();
        var casos = CrearCasos(db, otp, movimientos);
        var fecha = new DateOnly(2026, 9, 1);
        var id = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha, [new CuotaProgramada(1, fecha, 100m)]));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(id,
            1, 100m, fecha, DestinatarioPago.Institucion, null, string.Empty,
            MetodoPago.TransferenciaBancaria, "REF-OTP"));
        var comando = new ConfirmarDesembolsoCommand(id, 1, "123456");
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => casos.HandleAsync(comando));
        db.ChangeTracker.Clear();
        var store = new IntencionMovimientoFinancieroStore(db);
        var anterior = Assert.Single(await store.ObtenerPorBecaAsync(beca.Id));
        otp.EstadoConsulta = estado;
        otp.VinculacionCorrecta = vinculacionCorrecta;
        using var proveedor = new ServiceCollection().AddSingleton(casos).BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await db.Desembolsos.SingleAsync(x => x.CalendarioDesembolsoId == id)).Estado);
        Assert.Empty(movimientos.Intentos);
        Assert.Equal(1, otp.Consumos);
        var nuevas = await store.ObtenerPorBecaAsync(beca.Id);
        var nuevo = CrearCasos(db, otp, movimientos);
        if (!vinculacionCorrecta)
        {
            Assert.Single(nuevas);
            await Assert.ThrowsAsync<ConflictoOperacionException>(() => nuevo.HandleAsync(comando));
            Assert.Equal(1, otp.Consumos);
            return;
        }
        Assert.Empty(nuevas);
        otp.AntesDeConsumir = null;
        await nuevo.HandleAsync(comando);
        await casos.ReconciliarConfirmacionDesembolsoAsync(anterior);
        Assert.Single(movimientos.Registrados);
        Assert.Equal(2, otp.Consumos);
        Assert.Empty(await store.ObtenerPorBecaAsync(beca.Id));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task RecuperaConfirmacionTrasAckInciertoConLaMismaClaveSinReconsumirOtp(
        bool perderReciboOtp, bool recuperarAcusePrg)
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var otp = new OtpPrueba();
        var movimientos = new MovimientosPrueba
        {
            FallarDespuesDeRegistrarSiguiente = !perderReciboOtp,
            RecuperarAcuse = recuperarAcusePrg
        };
        var casos = CrearCasos(db, otp, movimientos);
        var fecha = new DateOnly(2026, 9, 1);
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId,
            1, 100m, fecha, DestinatarioPago.Institucion, null, string.Empty,
            MetodoPago.TransferenciaBancaria, "REF-ACK-INCIERTO"));
        var desembolsoId = (await db.Desembolsos.SingleAsync(
            item => item.CalendarioDesembolsoId == calendarioId)).Id;
        var clave = $"desembolso-confirmado-{desembolsoId:N}";
        otp.AntesDeConsumir = async () =>
        {
            var previa = await new IntencionMovimientoFinancieroStore(db).ObtenerAsync(clave);
            Assert.NotNull(previa);
            Assert.False(previa.ConfirmacionDesembolso?.OtpConsumido);
            if (perderReciboOtp)
                throw new DependenciaNoDisponibleException("MS-PLT");
        };

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            casos.HandleAsync(new ConfirmarDesembolsoCommand(calendarioId, 1, "123456")));

        db.ChangeTracker.Clear();
        var store = new IntencionMovimientoFinancieroStore(db);
        var pendiente = await store.ObtenerAsync(clave);
        Assert.NotNull(pendiente);
        Assert.True(pendiente.ConfirmacionDesembolso?.OtpIntentado);
        Assert.Equal(!perderReciboOtp, pendiente.ConfirmacionDesembolso?.OtpConsumido);
        if (perderReciboOtp)
        {
            Assert.Empty(movimientos.Intentos);
            otp.ReciboDisponible = true;
        }
        Assert.Equal(1, otp.Consumos);
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await db.Desembolsos.SingleAsync(item =>
                item.CalendarioDesembolsoId == calendarioId)).Estado);
        Assert.Equal(1500m,
            (await db.Becas.SingleAsync(item => item.Id == beca.Id)).MontoComprometidoPeriodoActual);

        db.ChangeTracker.Clear();
        using var proveedor = new ServiceCollection()
            .AddSingleton(CrearCasos(db, otp, movimientos))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        await job.Ejecutar();
        Assert.Equal(perderReciboOtp || recuperarAcusePrg ? new[] { clave } : [clave, clave], movimientos.Intentos
            .Select(item => item.ClaveIdempotencia).ToArray());
        Assert.Single(movimientos.Consultas);
        Assert.Equal(clave, movimientos.Consultas[0].ClaveIdempotencia);
        Assert.Single(movimientos.Registrados);
        Assert.Equal(1, otp.Consumos);
        Assert.Null(await store.ObtenerAsync(clave));
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.PagadoConfirmado,
            (await db.Desembolsos.SingleAsync(item =>
                item.CalendarioDesembolsoId == calendarioId)).Estado);
        var becaConfirmada = await db.Becas.SingleAsync(item => item.Id == beca.Id);
        Assert.Equal(1400m, becaConfirmada.MontoComprometidoPeriodoActual);
        Assert.Equal(100m, becaConfirmada.MontoDesembolsadoPeriodoActual);
    }

    [Fact]
    public async Task RecuperaConfirmacionTrasAckRemotoYRollbackLocal()
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        var movimientos = new MovimientosPrueba();
        var outbox = new OutboxPrueba();
        var otp = new OtpPrueba();
        var casos = CrearCasos(db, otp, movimientos, outbox: outbox);
        var fecha = new DateOnly(2026, 9, 1);
        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId,
            1, 100m, fecha, DestinatarioPago.Institucion, null, string.Empty,
            MetodoPago.TransferenciaBancaria, "REF-ACK-ROLLBACK"));
        outbox.FallarSiguiente = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            casos.HandleAsync(new ConfirmarDesembolsoCommand(calendarioId, 1, "123456")));

        db.ChangeTracker.Clear();
        var clave = Assert.Single(movimientos.Registrados).ClaveIdempotencia;
        var store = new IntencionMovimientoFinancieroStore(db);
        var pendiente = await store.ObtenerAsync(clave);
        Assert.NotNull(pendiente);
        Assert.True(pendiente.ConfirmacionDesembolso?.OtpConsumido);
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await db.Desembolsos.SingleAsync(item =>
                item.CalendarioDesembolsoId == calendarioId)).Estado);
        Assert.Equal(1, otp.Consumos);

        db.ChangeTracker.Clear();
        using var proveedor = new ServiceCollection()
            .AddSingleton(CrearCasos(db, otp, movimientos, outbox: outbox))
            .BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        Assert.Equal([clave, clave], movimientos.Intentos
            .Select(item => item.ClaveIdempotencia).ToArray());
        Assert.Single(movimientos.Registrados);
        Assert.Equal(1, otp.Consumos);
        Assert.Null(await store.ObtenerAsync(clave));
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.PagadoConfirmado,
            (await db.Desembolsos.SingleAsync(item =>
                item.CalendarioDesembolsoId == calendarioId)).Estado);
    }

    [Fact]
    public void ValidadoresRechazanEntradasSinEstadoOMontoValido()
    {
        var fecha = new DateOnly(2026, 9, 1);
        var calendario = new ProgramarCalendarioDesembolsoCommand(Guid.Empty, Guid.Empty,
            (FrecuenciaDesembolso)99, DestinatarioPago.Becario, -1m,
            fecha, fecha, []);
        var ejecucion = new RegistrarEjecucionDesembolsoCommand(Guid.Empty, 0, -1m,
            default, DestinatarioPago.Becario, null, string.Empty,
            MetodoPago.TransferenciaBancaria, string.Empty);

        Assert.False(new ProgramarCalendarioDesembolsoValidator().Validate(calendario).IsValid);
        Assert.False(new RegistrarEjecucionDesembolsoValidator().Validate(ejecucion).IsValid);
        Assert.False(new RegistrarIncidenciaDesembolsoValidator().Validate(
            new RegistrarIncidenciaDesembolsoCommand(Guid.NewGuid(), 1,
                EstadoDesembolso.Programado, "motivo", "banco")).IsValid);
        Assert.False(new ObtenerDesembolsosValidator().Validate(
            new ObtenerDesembolsosQuery(Guid.NewGuid(), 0, 101)).IsValid);
    }

    [Theory]
    [InlineData("OTP_EXPIRADO")]
    [InlineData("OTP_BLOQUEADO")]
    public async Task OtpRechazadoNoModificaDatosDePagoNiConfirmaCuota(string codigoError)
    {
        await using var db = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        db.Becas.Add(beca);
        await db.SaveChangesAsync();

        var otp = new OtpPrueba(codigoError);
        var casos = CrearCasos(db, otp);
        var fecha = new DateOnly(2026, 9, 1);
        var errorCuenta = await Assert.ThrowsAsync<OperacionNoPermitidaException>(() =>
            casos.HandleAsync(new ActualizarDatosPagoBecarioCommand(beca.Id, "Banco",
                "0102", TipoCuentaBancaria.Ahorro, "01020000000000000001", "V1234567", "123456")));
        Assert.Contains(codigoError, errorCuenta.Message);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(
            "Banco|0102|AHORRO|01020000000000000001|V1234567"u8)), otp.UltimaHuellaPayload);
        Assert.Empty(await db.DatosPagoBecarios.Where(item => item.BecaId == beca.Id).ToListAsync());

        var calendarioId = await casos.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        await casos.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId, 1,
            100m, fecha, DestinatarioPago.Institucion, null,
            "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
            MetodoPago.TransferenciaBancaria, "REF-OTP"));
        var errorPago = await Assert.ThrowsAsync<OperacionNoPermitidaException>(() =>
            casos.HandleAsync(new ConfirmarDesembolsoCommand(calendarioId, 1, "123456")));
        Assert.Contains(codigoError, errorPago.Message);
        db.ChangeTracker.Clear();
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await db.Desembolsos.SingleAsync(item => item.CalendarioDesembolsoId == calendarioId)).Estado);
        var becaActual = await db.Becas.SingleAsync(item => item.Id == beca.Id);
        Assert.Equal(0m, becaActual.MontoDesembolsadoPeriodoActual);
    }

    [Fact]
    public async Task RevocacionQueObtieneElBloqueoPrimeroImpideConfirmarYConsumirOtp()
    {
        await using var preparacion = _fixture.CrearContexto();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        preparacion.Becas.Add(beca);
        await preparacion.SaveChangesAsync();
        var fecha = new DateOnly(2026, 9, 1);
        var casosPreparacion = CrearCasos(preparacion);
        var calendarioId = await casosPreparacion.HandleAsync(new ProgramarCalendarioDesembolsoCommand(
            beca.Id, beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 1500m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)]));
        await casosPreparacion.HandleAsync(new RegistrarEjecucionDesembolsoCommand(calendarioId,
            1, 100m, fecha, DestinatarioPago.Institucion, null,
            "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==",
            MetodoPago.TransferenciaBancaria, "REF-CONC"));

        await using var contextoRevocacion = _fixture.CrearContexto();
        await using var contextoConfirmacion = _fixture.CrearContexto();
        await using var transaccion = await contextoRevocacion.Database.BeginTransactionAsync();
        var bloqueada = await new BecaRepository(contextoRevocacion)
            .ObtenerBecaParaActualizarAsync(beca.Id);
        Assert.NotNull(bloqueada);
        var otp = new OtpPrueba();
        var confirmacion = CrearCasos(contextoConfirmacion, otp).HandleAsync(
            new ConfirmarDesembolsoCommand(calendarioId, 1, "123456"));
        await Task.Delay(TimeSpan.FromMilliseconds(300));
        Assert.False(confirmacion.IsCompleted);
        Assert.Equal(0, otp.Consumos);

        var otpRevocacion = new OtpPrueba();
        var cicloVida = new CasosUsoCicloVidaBeca(
            new BecaRepository(contextoRevocacion),
            new CalendarioDesembolsoRepository(contextoRevocacion),
            new UnidadDeTrabajo(contextoRevocacion),
            new ContextoPrueba(), new RelojPrueba(), otpRevocacion,
            new OutboxPrueba(), new ProgramadorPrueba(),
            NullLogger<CasosUsoCicloVidaBeca>.Instance,
            new MovimientosPrueba(),
            new IntencionAceptacionOfertaStore(contextoRevocacion),
            new IntencionMovimientoFinancieroStore(contextoRevocacion));
        await cicloVida.HandleAsync(new RevocarBecaDefinitivamenteCommand(
            beca.Id, "Revocación justificada", "123456"));
        await transaccion.CommitAsync();

        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            confirmacion.WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.Equal(0, otp.Consumos);
        Assert.Equal(1, otpRevocacion.Consumos);
        Assert.Equal(TipoOperacionOTP.RevocarBeca, otpRevocacion.UltimaOperacion);
        await using var comprobacion = _fixture.CrearContexto();
        Assert.Equal(EstadoDesembolso.EnProceso,
            (await comprobacion.Desembolsos.SingleAsync(item =>
                item.CalendarioDesembolsoId == calendarioId)).Estado);
    }

    private static CasosUsoDesembolso CrearCasos(Infrastructure.Adapters.Persistence.BecasDbContext db,
        IOtpClient? otp = null, IMovimientoPresupuestoPrograma? movimientos = null,
        ICuentaInstitucionalPrograma? cuentaInstitucional = null,
        IOutboxBeca? outbox = null, IPlanDesembolsoPrograma? planes = null)
        => new(
            new CalendarioDesembolsoRepository(db),
            new DatosPagoBecarioRepository(db),
            new BecaRepository(db),
            new UnidadDeTrabajo(db),
            new ContextoPrueba(),
            new RelojPrueba(),
            new CifradorCuentaBancariaAesGcm(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
            otp ?? new OtpPrueba(),
            outbox ?? new OutboxPrueba(), movimientos ?? new MovimientosPrueba(),
            cuentaInstitucional ?? new CuentaInstitucionalPrueba(),
            new IntencionMovimientoFinancieroStore(db), planes ?? new PlanPrueba());

    private sealed class PlanPrueba(DestinatarioPago destinatario = DestinatarioPago.Institucion,
        decimal monto = 100m) : IPlanDesembolsoPrograma
    {
        public Task<PlanDesembolsoPrograma?> ObtenerAsync(Guid programaBecaId, Guid periodoAcademicoId,
            CancellationToken cancellationToken = default)
        {
            var fecha = new DateOnly(2026, 9, 1);
            return Task.FromResult<PlanDesembolsoPrograma?>(new PlanDesembolsoPrograma(
                programaBecaId, periodoAcademicoId, FrecuenciaDesembolso.Mensual, destinatario,
                fecha, fecha, [new CuotaProgramada(1, fecha, monto)]));
        }
    }

    private sealed class MovimientosPrueba : IMovimientoPresupuestoPrograma
    {
        private readonly HashSet<string> _clavesPersistidas = [];
        public bool Disponible { get; set; } = true;
        public bool RecuperarAcuse { get; init; }
        public bool FallarDespuesDeRegistrarSiguiente { get; set; }
        public List<MovimientoPresupuestoPrograma> Registrados { get; } = [];
        public List<MovimientoPresupuestoPrograma> Intentos { get; } = [];
        public List<(Guid ProgramaBecaId, string ClaveIdempotencia)> Consultas { get; } = [];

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
            Consultas.Add((programaBecaId, claveIdempotencia));
            if (RecuperarAcuse)
            {
                var registrado = Registrados.Single(m => m.ClaveIdempotencia == claveIdempotencia);
                return Task.FromResult<ResultadoMovimientoPresupuesto?>(new(
                    Guid.CreateVersion7(), registrado.ReferenciaId, claveIdempotencia,
                    "REGISTRADO", HuellaMovimientoPresupuesto.Calcular(registrado)));
            }
            return Task.FromResult<ResultadoMovimientoPresupuesto?>(null);
        }
    }

    private sealed class CuentaInstitucionalPrueba : ICuentaInstitucionalPrograma
    {
        public string? Snapshot { get; set; } =
            "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==";

        public Task<string?> ObtenerSnapshotCifradoAsync(Guid programaBecaId,
            Guid periodoAcademicoId, Guid costoMatriculaReferenciaId, CancellationToken cancellationToken = default)
            => Task.FromResult(Snapshot);
    }

    private sealed class OutboxPrueba : IOutboxBeca
    {
        public int Encolados { get; private set; }
        public bool FallarSiguiente { get; set; }

        public Task EncolarAsync(IDomainEvent evento, int aggregateVersion = 0,
            CancellationToken cancellationToken = default)
        {
            if (FallarSiguiente)
            {
                FallarSiguiente = false;
                throw new InvalidOperationException("Fallo después del ACK financiero.");
            }

            Encolados++;
            return Task.CompletedTask;
        }
    }

    private sealed class ContextoPrueba : IContextoOperacionActual
    {
        public Guid? UsuarioId { get; } = Guid.NewGuid();
        public string CorrelationId { get; } = Guid.NewGuid().ToString("D");
        public string? DireccionIp => null;
        public Guid? AutorizacionOtpId { get; } = Guid.NewGuid();
    }

    private sealed class RelojPrueba : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class OtpPrueba : IOtpClient
    {
        private readonly string? _codigoError;

        public OtpPrueba(string? codigoError = null) => _codigoError = codigoError;

        public int Consumos { get; private set; }

        public string? UltimaHuellaPayload { get; private set; }
        public TipoOperacionOTP? UltimaOperacion { get; private set; }

        public EstadoConciliacionOtp EstadoConsulta { get; set; } = EstadoConciliacionOtp.Pendiente;
        public bool VinculacionCorrecta { get; set; } = true;
        public bool ReciboDisponible { get; set; }
        public Func<Task>? AntesDeConsumir { get; set; }

        public async Task<ResultadoConsumoOtp> ConsumirAsync(Guid autorizacionOtpId,
            Guid usuarioId, TipoOperacionOTP operacion,
            string recursoTipo, Guid recursoId, string huellaPayload, string codigo,
            CancellationToken cancellationToken = default)
        {
            Consumos++;
            UltimaOperacion = operacion;
            UltimaHuellaPayload = huellaPayload;
            if (AntesDeConsumir is not null)
                await AntesDeConsumir();
            if (_codigoError is not null)
                return new ResultadoConsumoOtp(false, _codigoError);
            var huella = CalculadorHuellaVinculacionOtp.Calcular(
                autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, huellaPayload);
            return new ResultadoConsumoOtp(true, null, Guid.CreateVersion7(), autorizacionOtpId,
                $"otp-{autorizacionOtpId:N}", huella, DateTimeOffset.UtcNow);
        }

        public Task<ResultadoConsultaConsumoOtp> ConsultarConsumoAsync(Guid autorizacionOtpId,
            Guid usuarioId, TipoOperacionOTP operacion, string recursoTipo, Guid recursoId,
            string huellaPayload, CancellationToken cancellationToken = default)
            => Task.FromResult(ReciboDisponible
                ? new ResultadoConsultaConsumoOtp(EstadoConciliacionOtp.Consumido,
                    Guid.CreateVersion7(), autorizacionOtpId, $"otp-{autorizacionOtpId:N}",
                    CalculadorHuellaVinculacionOtp.Calcular(autorizacionOtpId, usuarioId,
                        operacion, recursoTipo, recursoId, huellaPayload), DateTimeOffset.UtcNow)
                : new ResultadoConsultaConsumoOtp(EstadoConsulta, null, autorizacionOtpId,
                    $"otp-{autorizacionOtpId:N}", VinculacionCorrecta
                        ? CalculadorHuellaVinculacionOtp.Calcular(autorizacionOtpId, usuarioId,
                            operacion, recursoTipo, recursoId, huellaPayload)
                        : "otra-huella"));
    }

    private sealed class ProgramadorPrueba : IProgramadorExpiracionOfertas
    {
        public Task<string> ProgramarAsync(Guid ofertaId, DateTimeOffset fechaVencimiento,
            CancellationToken cancellationToken = default)
            => Task.FromResult("job-prueba");

        public Task<bool> CancelarAsync(string referenciaJob,
            CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }
}
