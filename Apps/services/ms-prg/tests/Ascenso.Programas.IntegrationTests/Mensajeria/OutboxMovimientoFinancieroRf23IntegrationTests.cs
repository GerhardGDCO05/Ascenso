using System.Globalization;
using System.Text.Json;
using Ascenso.Programas.Application;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.AsignarPresupuestoDonantes;
using Ascenso.Programas.Application.Programas.Comandos.CerrarPeriodoPrograma;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ReajustarPresupuestoDonante;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerBalancePrograma;
using Ascenso.Programas.Domain.Donantes.Agregados;
using Ascenso.Programas.Domain.Donantes.ObjetosValor;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Persistence;
using FluentAssertions;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Mensajeria;

public sealed class OutboxMovimientoFinancieroRf23IntegrationTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000002301");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000002302");
    private static readonly Guid _universidadId = Guid.Parse("01966000-0000-7000-8000-000000002303");
    private static readonly Guid _carreraId = Guid.Parse("01966000-0000-7000-8000-000000002304");
    private static readonly DateTimeOffset _fechaBase = new(2026, 10, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var provider = ConstruirServiceProvider(_fechaBase);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramasDbContext>();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
        => await _postgres.DisposeAsync();

    [Fact]
    public async Task Debe_AplicarYRevertirLimpiamenteLaMigracionAgregarReservasRenovacionEnCurso()
    {
        await using var provider = ConstruirServiceProvider(_fechaBase);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramasDbContext>();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync("20261224054707_AgregarCamposRenovacionCalendarioYPlan");
        await db.Database.MigrateAsync();

        var migracionesAplicadas = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        migracionesAplicadas.Should().Contain(m => m.EndsWith("_AgregarReservasRenovacionEnCurso", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Debe_CuadrarBalanceConOutboxEnCicloFinancieroCompleto_ConVersionMonotonaYDec03SinDuplicados()
    {
        var reloj = new RelojMutable(_fechaBase);
        await using var provider = ConstruirServiceProvider(reloj);

        Guid donante1Id;
        Guid donante2Id;
        Guid programaId;
        Guid asignacionReajustableId;

        await using (var scopeSeed = provider.CreateAsyncScope())
        {
            var db = scopeSeed.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            var donante1 = CrearDonanteConSaldo("J-23000001-1", "Donante Uno", 20000.00m, "REF-RF23-001");
            var donante2 = CrearDonanteConSaldo("J-23000002-2", "Donante Dos", 10000.00m, "REF-RF23-002");
            var programa = ProgramaBeca.Crear(
                "BECA-RF23-PG",
                "Programa RF-23 Outbox",
                "Prueba integral RF-23",
                new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 2000.00m, "USD"),
                5,
                4,
                "2026-I",
                new DateOnly(2026, 1, 1),
                new DateOnly(2028, 12, 31),
                false,
                true,
                null,
                _usuarioId,
                _fechaBase);

            await db.Donantes.AddRangeAsync(donante1, donante2);
            await db.ProgramasBeca.AddAsync(programa);
            await db.GuardarCambiosAsync();

            donante1Id = donante1.Id;
            donante2Id = donante2.Id;
            programaId = programa.Id;
        }

        var ultimaVersion = 0;
        var cantidadEsperada = 0;

        // 1. Asignación multi-donante (2 eventos ASIGNACION_PRESUPUESTO con aggregateVersion estrictamente creciente + HechoReportable)
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<AsignarPresupuestoDonantesCommandHandler>();
            var detalle = await handler.HandleAsync(new AsignarPresupuestoDonantesCommand(
                programaId,
                [
                    new ItemAsignacionDonanteCommand(donante1Id, _periodoId.ToString("D"), 10000.00m),
                    new ItemAsignacionDonanteCommand(donante2Id, _periodoId.ToString("D"), 5000.00m)
                ],
                _usuarioId));

            asignacionReajustableId = detalle.AsignacionesFondo.Single(a => a.DonanteId == donante2Id).Id;
        }

        cantidadEsperada += 2;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "ASIGNACION_PRESUPUESTO", null);

        // 2. Reajuste de donante (-1000.00 -> Total 14000.00)
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ReajustarPresupuestoDonanteCommandHandler>();
            await handler.HandleAsync(new ReajustarPresupuestoDonanteCommand(
                programaId,
                asignacionReajustableId,
                1000.00m,
                _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "REAJUSTE_DONANTE", null);

        // Configurar y activar programa para operar reservas y movimientos
        await using (var scopeActivarPrg = provider.CreateAsyncScope())
        {
            var db = scopeActivarPrg.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            var programa = await db.ProgramasBeca.SingleAsync(p => p.Id == programaId);
            programa.ConfigurarElegibilidadYPermanencia(
                new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1000.00m, [_universidadId], [_carreraId]),
                new CondicionesPermanencia(15.00m, 4, 1, 20, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.LlamadoAtencion, 1.00m, 1, false),
                true,
                true,
                _usuarioId,
                reloj.Ahora);
            programa.Activar(_usuarioId, reloj.Ahora);
            await db.GuardarCambiosAsync();
        }

        // 3. Reserva de oferta (2000.00, 1 cupo)
        Guid reservaOferta1Id;
        var ofertaRef1 = Guid.Parse("01966000-0000-7000-8000-000000002310");
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
            var res = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programaId, "rf23-res-oferta-1", "OFERTA_BECA", ofertaRef1, _periodoId, 2000.00m, 1, _usuarioId));
            reservaOferta1Id = res.Datos.ReservaId;
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "RESERVA_OFERTA", null);

        // Replay idempotente -> NO debe duplicar evento en Outbox
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
            var replay = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programaId, "rf23-res-oferta-1", "OFERTA_BECA", ofertaRef1, _periodoId, 2000.00m, 1, _usuarioId));
            replay.EsReintento.Should().BeTrue();
        }

        (await ContarEventosMovimientoFinancieroAsync(provider)).Should().Be(cantidadEsperada);

        // 4. Reserva de renovación (1500.00, 0 cupos) -> va a reservasRenovacionEnCurso
        Guid reservaRenovId;
        var renovRef = Guid.Parse("01966000-0000-7000-8000-000000002311");
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
            var res = await handler.HandleAsync(new ReservarPresupuestoInternoCommand(
                programaId, "rf23-res-renov-1", "RENOVACION", renovRef, _periodoId, 1500.00m, 0, _usuarioId));
            reservaRenovId = res.Datos.ReservaId;
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "RESERVA_RENOVACION", null);

        // 5. Confirmar y activar reserva de oferta 1 -> pasa a comprometidoBecasActivas
        await using (var scope = provider.CreateAsyncScope())
        {
            var confirmar = scope.ServiceProvider.GetRequiredService<ConfirmarReservaInternaCommandHandler>();
            await confirmar.HandleAsync(new ConfirmarReservaInternaCommand(programaId, reservaOferta1Id, "rf23-conf-1", _usuarioId));

            var activar = scope.ServiceProvider.GetRequiredService<ActivarReservaInternaCommandHandler>();
            await activar.HandleAsync(new ActivarReservaInternaCommand(programaId, reservaOferta1Id, "rf23-act-1", _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "ACTIVACION_RESERVA", null);

        // 6. Desembolso confirmado (500.00) -> baja comprometidoBecasActivas, sube presupuestoEjecutado
        var beca1Id = Guid.Parse("01966000-0000-7000-8000-000000002320");
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-desemb-1", beca1Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002321"), "DESEMBOLSO_CONFIRMADO", 500.00m, _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "DESEMBOLSO_CONFIRMADO", null);

        // 7. Suspensión (1500.00) -> traslada a comprometidoBecasSuspendidas y cuposSuspendidos
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-susp-1", beca1Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002322"), "SUSPENSION", 1500.00m, _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "SUSPENSION", null);

        // 8. Reanudación (1500.00) -> devuelve a comprometidoBecasActivas
        reloj.Avanzar(TimeSpan.FromMinutes(1));
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-rean-1", beca1Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002323"), "REANUDACION", 1500.00m, _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "REANUDACION", null);

        // 9. Revocación definitiva (1500.00) -> tipoCierre = REVOCACION_DEFINITIVA, conserva 500.00 ejecutados
        reloj.Avanzar(TimeSpan.FromMinutes(1));
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-revoc-1", beca1Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002324"), "REVOCACION", 1500.00m, _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "REVOCACION", "REVOCACION_DEFINITIVA");

        // Rechazo 409 (doble revocación con clave nueva) -> NO debe emitir evento en Outbox
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            var accion = () => handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-revoc-duplicada", beca1Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002325"), "REVOCACION", 100.00m, _usuarioId));
            await accion.Should().ThrowAsync<BecaYaLiquidadaException>();
        }

        (await ContarEventosMovimientoFinancieroAsync(provider)).Should().Be(cantidadEsperada);

        // 10. Liberación de renovación con motivo de rechazo -> tipoCierre = OFERTA_RECHAZADA (DEC-03)
        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<LiberarReservaInternaCommandHandler>();
            await handler.HandleAsync(new LiberarReservaInternaCommand(
                programaId, reservaRenovId, "rf23-lib-renov-1", "Oferta rechazada por el becario", _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "LIBERACION_RESERVA", "OFERTA_RECHAZADA");

        // 11. Reserva de oferta 2 que expira por TTL -> tipoCierre = OFERTA_EXPIRADA (DEC-03) y version post-ExecuteUpdateAsync
        await using (var scope = provider.CreateAsyncScope())
        {
            var reservar = scope.ServiceProvider.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
            await reservar.HandleAsync(new ReservarPresupuestoInternoCommand(
                programaId, "rf23-res-oferta-ttl", "OFERTA_BECA", Guid.Parse("01966000-0000-7000-8000-000000002330"), _periodoId, 1000.00m, 1, _usuarioId));
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "RESERVA_OFERTA", null);

        reloj.Avanzar(TimeSpan.FromMinutes(10));
        await using (var scope = provider.CreateAsyncScope())
        {
            var expirar = scope.ServiceProvider.GetRequiredService<ExpirarReservasPendientesCommandHandler>();
            var expiradas = await expirar.HandleAsync(new ExpirarReservasPendientesCommand(_usuarioId));
            expiradas.Should().Be(1);
        }

        cantidadEsperada += 1;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "EXPIRACION_RESERVA", "OFERTA_EXPIRADA");

        // 12. Activar oferta 3, desembolsar todo y concluir beca (CONCLUSION_BECA)
        var beca2Id = Guid.Parse("01966000-0000-7000-8000-000000002340");
        Guid reservaOferta3Id;
        await using (var scope = provider.CreateAsyncScope())
        {
            var reservar = scope.ServiceProvider.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
            var res = await reservar.HandleAsync(new ReservarPresupuestoInternoCommand(
                programaId, "rf23-res-oferta-3", "OFERTA_BECA", Guid.Parse("01966000-0000-7000-8000-000000002341"), _periodoId, 1000.00m, 1, _usuarioId));
            reservaOferta3Id = res.Datos.ReservaId;

            var confirmar = scope.ServiceProvider.GetRequiredService<ConfirmarReservaInternaCommandHandler>();
            await confirmar.HandleAsync(new ConfirmarReservaInternaCommand(programaId, reservaOferta3Id, "rf23-conf-3", _usuarioId));

            var activar = scope.ServiceProvider.GetRequiredService<ActivarReservaInternaCommandHandler>();
            await activar.HandleAsync(new ActivarReservaInternaCommand(programaId, reservaOferta3Id, "rf23-act-3", _usuarioId));

            var mov = scope.ServiceProvider.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
            await mov.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
                programaId, "rf23-desemb-2", beca2Id, _periodoId, Guid.Parse("01966000-0000-7000-8000-000000002342"), "DESEMBOLSO_CONFIRMADO", 1000.00m, _usuarioId));

            var concluir = scope.ServiceProvider.GetRequiredService<LiberarCupoOcupadoInternoCommandHandler>();
            await concluir.HandleAsync(new LiberarCupoOcupadoInternoCommand(
                programaId, beca2Id, "rf23-concl-2", _periodoId, "CONCLUSION_RENOVACION", _usuarioId));
        }

        cantidadEsperada += 4;
        ultimaVersion = await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "CONCLUSION_BECA", null);

        // 13. Cierre de período (CIERRE_PERIODO)
        await using (var scope = provider.CreateAsyncScope())
        {
            var cierre = scope.ServiceProvider.GetRequiredService<CerrarPeriodoProgramaCommandHandler>();
            await cierre.HandleAsync(new CerrarPeriodoProgramaCommand(
                programaId, _periodoId.ToString("D"), "Cierre contable RF-23", false, _usuarioId));
        }

        cantidadEsperada += 1;
        await VerificarUltimoEventoCuadraConBalanceAsync(
            provider, programaId, cantidadEsperada, ultimaVersion, "CIERRE_PERIODO", null);
    }

    [Fact]
    public async Task Debe_CuadrarCortesAlRevocarOfertaYTransferirSaldoSinDuplicarCupoNiOutbox()
    {
        await using var provider = ConstruirServiceProvider(_fechaBase);
        var titular = Guid.NewGuid();
        var becaPendiente = Guid.NewGuid();
        var oferta = Guid.NewGuid();
        var periodoDestino = Guid.NewGuid();
        Guid programaId;
        Guid reservaActiva;
        await using (var seed = provider.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            var donante = CrearDonanteConSaldo("J-23000003-3", "Donante prueba", 3000m, "REF-RF23-003");
            var programa = ProgramaBeca.Crear("BECA-RF23-CONT", "Continuidad", "Prueba de saldo",
                new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0m, 1500m, "USD"), 2, 4, "2026-I",
                new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31), false, true, null, _usuarioId, _fechaBase);
            programa.AsignarFondoDonante(donante.Id, _periodoId.ToString("D"), 3000m, _usuarioId, _fechaBase);
            programa.ConfigurarElegibilidadYPermanencia(
                new CriteriosElegibilidadPrograma(15m, 17, 25, 1000m, [_universidadId], [_carreraId]),
                new CondicionesPermanencia(15m, 4, 1, 20, FrecuenciaReporteAcademico.Semestral,
                    ConsecuenciaIncumplimiento.LlamadoAtencion, 1m, 1, false), true, true, _usuarioId, _fechaBase);
            programa.Activar(_usuarioId, _fechaBase);
            programaId = programa.Id;
            reservaActiva = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1500m,
                "Beca inicial", _usuarioId, _fechaBase, becaId: titular).Reserva.Id;
            programa.ConfirmarReservaInterna(reservaActiva, _usuarioId, _fechaBase);
            programa.ActivarReservaInterna(reservaActiva, _usuarioId, _fechaBase);
            programa.RegistrarDesembolsoConfirmado(titular, Guid.NewGuid(), _periodoId.ToString("D"), 1000m, _usuarioId, _fechaBase);
            db.Donantes.Add(donante);
            db.ProgramasBeca.Add(programa);
            await db.GuardarCambiosAsync();
        }

        await using var scope = provider.CreateAsyncScope();
        var servicios = scope.ServiceProvider;
        var reservar = servicios.GetRequiredService<ReservarPresupuestoInternoCommandHandler>();
        var confirmar = servicios.GetRequiredService<ConfirmarReservaInternaCommandHandler>();
        var activar = servicios.GetRequiredService<ActivarReservaInternaCommandHandler>();
        var registrar = servicios.GetRequiredService<RegistrarMovimientoPresupuestoInternoCommandHandler>();
        var reserva = await reservar.HandleAsync(new ReservarPresupuestoInternoCommand(
            programaId, "reserva-oferta", "OFERTA_BECA", oferta, _periodoId, 1500m, 1, _usuarioId, BecaId: becaPendiente));
        await confirmar.HandleAsync(new ConfirmarReservaInternaCommand(programaId, reserva.Datos.ReservaId, "confirmar-oferta", _usuarioId));
        var revocar = new RegistrarMovimientoPresupuestoInternoCommand(programaId, "revocar-oferta", becaPendiente,
            _periodoId, oferta, "REVOCACION", 1500m, _usuarioId, ReservaId: reserva.Datos.ReservaId);
        await registrar.HandleAsync(revocar);
        (await registrar.HandleAsync(revocar)).EsReintento.Should().BeTrue();
        var version = await VerificarUltimoEventoCuadraConBalanceAsync(provider, programaId, 2, 0, "REVOCACION", "REVOCACION_DEFINITIVA");
        var renovar = new ReservarPresupuestoInternoCommand(programaId, "reserva-renovacion", "RENOVACION",
            Guid.NewGuid(), periodoDestino, 1500m, 0, _usuarioId, BecaAnteriorId: titular,
            ReservaAnteriorId: reservaActiva, SaldoAnterior: 500m);
        var sinOrigen = () => reservar.HandleAsync(renovar with { ReservaAnteriorId = null });
        await sinOrigen.Should().ThrowAsync<FluentValidation.ValidationException>();
        var nueva = await reservar.HandleAsync(renovar);
        version = await VerificarUltimoEventoCuadraConBalanceAsync(provider, programaId, 3, version, "RESERVA_RENOVACION", null);
        await confirmar.HandleAsync(new ConfirmarReservaInternaCommand(programaId, nueva.Datos.ReservaId, "confirmar-renovacion", _usuarioId));
        var activacion = new ActivarReservaInternaCommand(programaId, nueva.Datos.ReservaId, "activar-renovacion", _usuarioId);
        await activar.HandleAsync(activacion);
        (await activar.HandleAsync(activacion)).EsReintento.Should().BeTrue();
        await VerificarUltimoEventoCuadraConBalanceAsync(provider, programaId, 4, version, "ACTIVACION_RESERVA", null);
        var balance = await servicios.GetRequiredService<ObtenerBalanceProgramaQueryHandler>()
            .HandleAsync(new ObtenerBalanceProgramaQuery(programaId));
        balance.CuposOcupados.Should().Be(1);
        balance.CuposReservados.Should().Be(0);
        balance.ComprometidoBecasActivas.Should().Be(1500m);
        balance.PresupuestoDisponible.Should().Be(500m);
        balance.PresupuestoEjecutado.Should().Be(1000m);
    }

    private static async Task<int> VerificarUltimoEventoCuadraConBalanceAsync(
        ServiceProvider provider,
        Guid programaId,
        int cantidadEsperada,
        int ultimaVersionPrevia,
        string tipoOperacionEsperado,
        string? tipoCierreEsperado)
    {
        await using var scope = provider.CreateAsyncScope();
        var balanceHandler = scope.ServiceProvider.GetRequiredService<ObtenerBalanceProgramaQueryHandler>();
        var balance = await balanceHandler.HandleAsync(new ObtenerBalanceProgramaQuery(programaId));

        var db = scope.ServiceProvider.GetRequiredService<ProgramasDbContext>();
        var mensajes = await ObtenerEventosMovimientoFinancieroAsync(db);
        mensajes.Should().HaveCount(cantidadEsperada);

        // Verificar monotonicidad estricta de aggregateVersion en toda la secuencia
        var versiones = mensajes.Select(m => m.RootElement.GetProperty("message").GetProperty("aggregateVersion").GetInt32()).ToArray();
        for (var i = 1; i < versiones.Length; i++)
        {
            versiones[i].Should().BeGreaterThan(versiones[i - 1]);
        }

        var ultimo = mensajes[^1].RootElement.GetProperty("message");
        var versionActual = ultimo.GetProperty("aggregateVersion").GetInt32();
        versionActual.Should().BeGreaterThan(ultimaVersionPrevia);
        ultimo.GetProperty("version").GetInt32().Should().Be(1);
        ultimo.GetProperty("producer").GetString().Should().Be("ms-prg");
        ultimo.GetProperty("aggregateId").GetGuid().Should().Be(programaId);

        var payload = ultimo.GetProperty("payload");
        payload.GetProperty("programaBecaId").GetGuid().Should().Be(programaId);
        payload.GetProperty("tipoOperacion").GetString().Should().Be(tipoOperacionEsperado);
        var tipoCierreActual = payload.GetProperty("tipoCierre").ValueKind == JsonValueKind.Null
            ? null
            : payload.GetProperty("tipoCierre").GetString();
        tipoCierreActual.Should().Be(tipoCierreEsperado);

        LeerDecimal(payload.GetProperty("presupuestoTotalAsignado")).Should().Be(balance.PresupuestoTotalAsignado);
        LeerDecimal(payload.GetProperty("montoDesembolsadoEjecutado")).Should().Be(balance.PresupuestoEjecutado);
        LeerDecimal(payload.GetProperty("comprometidoOfertasPendientes")).Should().Be(balance.ComprometidoOfertasPendientes);
        LeerDecimal(payload.GetProperty("comprometidoBecasActivas")).Should().Be(balance.ComprometidoBecasActivas);
        LeerDecimal(payload.GetProperty("comprometidoBecasSuspendidas")).Should().Be(balance.ComprometidoBecasSuspendidas);
        LeerDecimal(payload.GetProperty("reservasRenovacionEnCurso")).Should().Be(balance.ReservasRenovacionEnCurso);
        LeerDecimal(payload.GetProperty("presupuestoDisponible")).Should().Be(balance.PresupuestoDisponible);
        balance.PresupuestoReservado.Should().Be(balance.ComprometidoOfertasPendientes + balance.ReservasRenovacionEnCurso);

        payload.GetProperty("cupoTotal").GetInt32().Should().Be(balance.CupoTotal);
        payload.GetProperty("cuposOcupadosActivos").GetInt32().Should().Be(balance.CuposOcupados);
        payload.GetProperty("cuposSuspendidos").GetInt32().Should().Be(balance.CuposSuspendidos);
        payload.GetProperty("cuposRetenidosEnOfertas").GetInt32().Should().Be(balance.CuposReservados);
        payload.GetProperty("becasActivas").GetInt32().Should().Be(balance.CuposOcupados);
        payload.GetProperty("becasSuspendidas").GetInt32().Should().Be(balance.CuposSuspendidos);

        foreach (var doc in mensajes)
        {
            doc.Dispose();
        }

        return versionActual;
    }

    private static async Task<int> ContarEventosMovimientoFinancieroAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramasDbContext>();
        var docs = await ObtenerEventosMovimientoFinancieroAsync(db);
        var total = docs.Count;
        foreach (var doc in docs)
        {
            doc.Dispose();
        }

        return total;
    }

    private static async Task<List<JsonDocument>> ObtenerEventosMovimientoFinancieroAsync(ProgramasDbContext db)
    {
        var filas = await db.Set<OutboxMessage>()
            .AsNoTracking()
            .OrderBy(m => m.SequenceNumber)
            .ToListAsync();

        var resultado = new List<JsonDocument>();
        foreach (var fila in filas)
        {
            var doc = JsonDocument.Parse(fila.Body);
            var tipos = doc.RootElement.GetProperty("messageType")
                .EnumerateArray()
                .Select(e => e.GetString())
                .ToArray();

            if (tipos.Any(t => t is not null && t.Contains("MovimientoFinancieroPrograma", StringComparison.Ordinal)))
            {
                resultado.Add(doc);
            }
            else
            {
                doc.Dispose();
            }
        }

        return resultado;
    }

    private static decimal LeerDecimal(JsonElement elemento)
        => elemento.ValueKind == JsonValueKind.Number
            ? elemento.GetDecimal()
            : decimal.Parse(elemento.GetString()!, CultureInfo.InvariantCulture);

    private static Donante CrearDonanteConSaldo(string rif, string nombre, decimal saldo, string referencia)
    {
        var donante = Donante.Crear(
            TipoDonante.Empresa,
            nombre,
            rif,
            "donante@test.org",
            "+584121234567",
            "Av. Principal, Caracas",
            new ContactoDonante("Contacto", "Director", "contacto@test.org", "+584121234567"),
            _usuarioId,
            _fechaBase);

        donante.RegistrarAporte(
            saldo,
            "USD",
            "2026-I",
            _fechaBase,
            "Banco Mercantil",
            referencia,
            $"https://storage.googleapis.com/ascenso/donantes/{donante.Id}/aportes/01966000-0000-7000-8000-000000002399.pdf",
            _usuarioId);

        return donante;
    }

    private ServiceProvider ConstruirServiceProvider(DateTimeOffset fechaFija)
        => ConstruirServiceProvider(new RelojMutable(fechaFija));

    private ServiceProvider ConstruirServiceProvider(RelojMutable reloj)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "InMemory"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarAplicacionProgramas();
        servicios.AgregarInfraestructuraProgramas(_postgres.GetConnectionString(), configuracion);
        servicios.Replace(ServiceDescriptor.Singleton<IRelojConvocatorias>(reloj));
        return servicios.BuildServiceProvider();
    }

    private sealed class RelojMutable : IRelojConvocatorias
    {
        public RelojMutable(DateTimeOffset inicio) => Ahora = inicio;

        public DateTimeOffset Ahora { get; private set; }

        public void Avanzar(TimeSpan delta) => Ahora = Ahora.Add(delta);
    }
}
