using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp;

// RN-PLT-03: Persistencia real en PostgreSQL (migración, CHECKs, índice único parcial,
// persistencia sin rollback de fallos/bloqueos y concurrencia real con FOR UPDATE).
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AutorizacionOtpPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public AutorizacionOtpPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // RN-PLT-03: La tabla plataforma.autorizaciones_otp valida CHECK constraints reales de estado, operación y campos de consumo/bloqueo.
    [Fact]
    public async Task MigracionAutorizacionesOtp_EnPostgreSqlReal_AplicaCheckConstraintsEIndiceUnicoParcial()
    {
        // Arrange
        await using var ctx = _fixture.CrearContexto();
        var proveedor = new ProveedorCodigoOtpCriptografico();
        var otp1 = AutorizacionOTP.Emitir(
            UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc),
            Guid.NewGuid(),
            TipoOperacionOtp.ConfirmarDesembolso,
            "DESEMBOLSO",
            Guid.NewGuid(),
            "HUELLA1",
            proveedor.CalcularHash("123456"),
            OtpIntegracionMother.FechaBaseUtc,
            Guid.NewGuid());
        var otp2 = AutorizacionOTP.Emitir(
            UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc.AddSeconds(1)),
            Guid.NewGuid(),
            TipoOperacionOtp.ModificarDatosPago,
            "BECA",
            Guid.NewGuid(),
            "HUELLA2",
            proveedor.CalcularHash("654321"),
            OtpIntegracionMother.FechaBaseUtc,
            Guid.NewGuid());

        // Act: Dos filas PENDIENTE con clave_idempotencia = NULL deben coexistir (índice único parcial)
        await ctx.AutorizacionesOtp.AddRangeAsync(otp1, otp2);
        await ctx.GuardarCambiosAsync();

        // Assert: CHECK ck_autorizaciones_otp_consumo_completo rechaza estado CONSUMIDA sin recibo/clave/fecha
        var sqlConsumoInvalido = () => ctx.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE plataforma.autorizaciones_otp SET estado = 'CONSUMIDA' WHERE id = {otp1.Id}");
        var exConsumo = await sqlConsumoInvalido.Should().ThrowAsync<PostgresException>();
        exConsumo.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exConsumo.Which.ConstraintName.Should().Be("ck_autorizaciones_otp_consumo_completo");

        // Assert: CHECK ck_autorizaciones_otp_bloqueo_fecha rechaza estado BLOQUEADA sin bloqueado_hasta
        var sqlBloqueoInvalido = () => ctx.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE plataforma.autorizaciones_otp SET estado = 'BLOQUEADA' WHERE id = {otp2.Id}");
        var exBloqueo = await sqlBloqueoInvalido.Should().ThrowAsync<PostgresException>();
        exBloqueo.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exBloqueo.Which.ConstraintName.Should().Be("ck_autorizaciones_otp_bloqueo_fecha");

        // Assert: Índice único parcial ux_autorizaciones_otp_clave_idempotencia se traduce a OtpIdempotenciaConflictoException
        var claveCompartida = $"dup-{Guid.NewGuid():N}";
        otp1.Consumir(UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc.AddSeconds(5)), claveCompartida, OtpIntegracionMother.FechaBaseUtc.AddSeconds(5), UsuarioSistema.Id);
        await ctx.GuardarCambiosAsync();

        otp2.Consumir(UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc.AddSeconds(6)), claveCompartida, OtpIntegracionMother.FechaBaseUtc.AddSeconds(6), UsuarioSistema.Id);
        var guardarDuplicado = () => ctx.GuardarCambiosAsync();
        await guardarDuplicado.Should().ThrowAsync<OtpIdempotenciaConflictoException>();
    }

    // RN-PLT-03 (CRÍTICO): Tras 422 (intentos 1-2) y tras el 3.er fallo 403, intentos_fallidos y BLOQUEADA persisten en PostgreSQL sin rollback.
    [Fact]
    public async Task ConsumirOtp_ConTresFallosConsecutivosEnPostgreSql_PersisteIntentosYBloqueoSinRollback()
    {
        // Arrange
        var proveedor = new ProveedorCodigoOtpCriptografico();
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc);
        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        var otpId = UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc);

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            var autorizacion = AutorizacionOTP.Emitir(
                otpId,
                usuarioId,
                TipoOperacionOtp.ConfirmarDesembolso,
                OtpIntegracionMother.RecursoTipoDefecto,
                recursoId,
                OtpIntegracionMother.HuellaPayloadDefecto,
                proveedor.CalcularHash("998877"),
                OtpIntegracionMother.FechaBaseUtc,
                usuarioId);
            await ctxSemilla.AutorizacionesOtp.AddAsync(autorizacion);
            await ctxSemilla.GuardarCambiosAsync();
        }

        // Act 1: 1.er fallo -> 422 OTP_INVALIDO
        reloj.Avanzar(TimeSpan.FromSeconds(30));
        await using (var ctx1 = _fixture.CrearContexto())
        {
            var handler1 = CrearConsumirHandler(ctx1, proveedor, reloj);
            var intento1 = () => handler1.EjecutarAsync(CrearComando(otpId, usuarioId, recursoId, "000001", $"k1-{otpId:N}"));
            await intento1.Should().ThrowAsync<OtpInvalidoException>();
        }

        // Assert 1 (contexto fresco de PostgreSQL): intentos_fallidos == 1 realmente confirmado
        await using (var ctxCheck1 = _fixture.CrearContexto())
        {
            var enBd1 = await ctxCheck1.AutorizacionesOtp.AsNoTracking().SingleAsync(a => a.Id == otpId);
            enBd1.IntentosFallidos.Should().Be(1);
            enBd1.Estado.Should().Be(EstadoOtp.Pendiente);
            enBd1.BloqueadoHasta.Should().BeNull();
        }

        // Act 2: 2.° fallo -> 422 OTP_INVALIDO
        reloj.Avanzar(TimeSpan.FromSeconds(30));
        await using (var ctx2 = _fixture.CrearContexto())
        {
            var handler2 = CrearConsumirHandler(ctx2, proveedor, reloj);
            var intento2 = () => handler2.EjecutarAsync(CrearComando(otpId, usuarioId, recursoId, "000002", $"k2-{otpId:N}"));
            await intento2.Should().ThrowAsync<OtpInvalidoException>();
        }

        // Act 3: 3.er fallo -> 403 OTP_BLOQUEADO
        reloj.Avanzar(TimeSpan.FromSeconds(30));
        var instanteBloqueo = reloj.GetUtcNow();
        await using (var ctx3 = _fixture.CrearContexto())
        {
            var handler3 = CrearConsumirHandler(ctx3, proveedor, reloj);
            var intento3 = () => handler3.EjecutarAsync(CrearComando(otpId, usuarioId, recursoId, "000003", $"k3-{otpId:N}"));
            await intento3.Should().ThrowAsync<OtpBloqueadoException>();
        }

        // Assert 3 (contexto fresco de PostgreSQL): intentos_fallidos == 3, estado == BLOQUEADA y bloqueado_hasta == +15 min
        await using (var ctxCheck3 = _fixture.CrearContexto())
        {
            var enBd3 = await ctxCheck3.AutorizacionesOtp.AsNoTracking().SingleAsync(a => a.Id == otpId);
            enBd3.IntentosFallidos.Should().Be(3);
            enBd3.Estado.Should().Be(EstadoOtp.Bloqueada);
            enBd3.BloqueadoHasta.Should().Be(instanteBloqueo.AddMinutes(15));
        }
    }

    // RN-PLT-03 (CONCURRENCIA REAL): Dos tareas simultáneas con claves distintas sobre el mismo OTP -> 1 éxito (200) y 1 conflicto (409 OTP_YA_CONSUMIDO).
    [Fact]
    public async Task ConsumirOtp_DosSolicitudesConcurrentesConClavesDistintas_ExactamenteUnaConsumeYOtraRecibe409()
    {
        // Arrange
        var proveedor = new ProveedorCodigoOtpCriptografico();
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc.AddMinutes(1));
        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        var otpId = UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc);
        const string codigoCorrecto = "554433";

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            var autorizacion = AutorizacionOTP.Emitir(
                otpId,
                usuarioId,
                TipoOperacionOtp.RevocarBeca,
                "BECA",
                recursoId,
                OtpIntegracionMother.HuellaPayloadDefecto,
                proveedor.CalcularHash(codigoCorrecto),
                OtpIntegracionMother.FechaBaseUtc,
                usuarioId);
            await ctxSemilla.AutorizacionesOtp.AddAsync(autorizacion);
            await ctxSemilla.GuardarCambiosAsync();
        }

        var barrera = new SemaphoreSlim(0, 2);

        async Task<(bool Exito, Guid? ReciboId, Exception? Error)> EjecutarConsumoAsync(string claveIdempotencia)
        {
            await using var ctx = _fixture.CrearContexto();
            var handler = CrearConsumirHandler(ctx, proveedor, reloj);
            await barrera.WaitAsync();
            try
            {
                var respuesta = await handler.EjecutarAsync(
                    new ConsumirOtpCommand(
                        otpId,
                        usuarioId,
                        "REVOCAR_BECA",
                        "BECA",
                        recursoId,
                        OtpIntegracionMother.HuellaPayloadDefecto,
                        codigoCorrecto,
                        claveIdempotencia,
                        Guid.NewGuid().ToString("D")));
                return (true, respuesta.ReciboConsumoId, null);
            }
            catch (Exception ex)
            {
                return (false, null, ex);
            }
        }

        // Act
        var tarea1 = EjecutarConsumoAsync($"conc-a-{otpId:N}");
        var tarea2 = EjecutarConsumoAsync($"conc-b-{otpId:N}");
        barrera.Release(2);
        var resultados = await Task.WhenAll(tarea1, tarea2);

        // Assert
        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Count(r => !r.Exito).Should().Be(1);
        resultados.Single(r => !r.Exito).Error.Should().BeOfType<OtpYaConsumidoException>();

        await using var ctxFinal = _fixture.CrearContexto();
        var enBd = await ctxFinal.AutorizacionesOtp.AsNoTracking().SingleAsync(a => a.Id == otpId);
        enBd.Estado.Should().Be(EstadoOtp.Consumida);
        enBd.ReciboConsumoId.Should().Be(resultados.Single(r => r.Exito).ReciboId);
    }

    // RN-PLT-03 (CONCURRENCIA REAL IDEMPOTENTE): Dos solicitudes simultáneas con la MISMA clave y misma huella retornan el mismo reciboConsumoId.
    [Fact]
    public async Task ConsumirOtp_DosSolicitudesConcurrentesConMismaClaveYHuella_AmbasRetornanMismoRecibo()
    {
        // Arrange
        var proveedor = new ProveedorCodigoOtpCriptografico();
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc.AddMinutes(1));
        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        var otpId = UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc);
        const string codigoCorrecto = "776655";
        var claveComun = $"otp-{otpId:N}";

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            var autorizacion = AutorizacionOTP.Emitir(
                otpId,
                usuarioId,
                TipoOperacionOtp.ConfirmarDesembolso,
                OtpIntegracionMother.RecursoTipoDefecto,
                recursoId,
                OtpIntegracionMother.HuellaPayloadDefecto,
                proveedor.CalcularHash(codigoCorrecto),
                OtpIntegracionMother.FechaBaseUtc,
                usuarioId);
            await ctxSemilla.AutorizacionesOtp.AddAsync(autorizacion);
            await ctxSemilla.GuardarCambiosAsync();
        }

        var barrera = new SemaphoreSlim(0, 2);

        async Task<Guid> EjecutarConsumoIdempotenteAsync()
        {
            await using var ctx = _fixture.CrearContexto();
            var handler = CrearConsumirHandler(ctx, proveedor, reloj);
            await barrera.WaitAsync();
            var respuesta = await handler.EjecutarAsync(
                CrearComando(otpId, usuarioId, recursoId, codigoCorrecto, claveComun));
            return respuesta.ReciboConsumoId;
        }

        // Act
        var tarea1 = EjecutarConsumoIdempotenteAsync();
        var tarea2 = EjecutarConsumoIdempotenteAsync();
        barrera.Release(2);
        var recibos = await Task.WhenAll(tarea1, tarea2);

        // Assert
        recibos[0].Should().NotBeEmpty();
        recibos[0].Should().Be(recibos[1]);
    }

    // RN-PLT-03: Si IServicioCorreoElectronico falla durante SolicitarOtp, no queda ninguna fila huérfana en PostgreSQL.
    [Fact]
    public async Task SolicitarOtp_CuandoFallaEnvioDeCorreoEnPostgreSql_NoDejaAutorizacionHuerfanaEnBd()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var correoFalla = new ServicioCorreoOtpEspia
        {
            ExcepcionSimulada = new InvalidOperationException("SMTP fuera de servicio")
        };
        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioId);
        usuarioActual.CorreoElectronico.Returns("fallo.smtp@ascenso.edu");

        await using var ctx = _fixture.CrearContexto();
        var handler = new SolicitarOtpCommandHandler(
            new AutorizacionOtpRepository(ctx),
            new ProveedorCodigoOtpCriptografico(),
            Substitute.For<IResolvedorDestinatarioCorreo>(),
            correoFalla,
            ctx,
            usuarioActual,
            new SolicitarOtpCommandValidator(),
            new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc));

        // Act
        var accion = () => handler.EjecutarAsync(new SolicitarOtpCommand(
            OtpIntegracionMother.OperacionDefecto,
            OtpIntegracionMother.RecursoTipoDefecto,
            Guid.NewGuid(),
            OtpIntegracionMother.HuellaPayloadDefecto));

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();

        await using var ctxCheck = _fixture.CrearContexto();
        var cantidad = await ctxCheck.AutorizacionesOtp.AsNoTracking().CountAsync(a => a.UsuarioId == usuarioId);
        cantidad.Should().Be(0);
    }

    private static ConsumirOtpCommandHandler CrearConsumirHandler(
        PlataformaDbContext ctx,
        ProveedorCodigoOtpCriptografico proveedor,
        TimeProvider reloj)
        => new(
            new AutorizacionOtpRepository(ctx),
            proveedor,
            ctx,
            Substitute.For<IPublicadorEventosPlataforma>(),
            Substitute.For<IRegistradorFalloAuditoria>(),
            new ConsumirOtpCommandValidator(),
            reloj);

    private static ConsumirOtpCommand CrearComando(
        Guid otpId,
        Guid usuarioId,
        Guid recursoId,
        string codigo,
        string claveIdempotencia)
        => new(
            otpId,
            usuarioId,
            OtpIntegracionMother.OperacionDefecto,
            OtpIntegracionMother.RecursoTipoDefecto,
            recursoId,
            OtpIntegracionMother.HuellaPayloadDefecto,
            codigo,
            claveIdempotencia,
            Guid.NewGuid().ToString("D"));
}
