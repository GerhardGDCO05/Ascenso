using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using Ascenso.Becas.Infrastructure.Adapters.Seguridad;
using Ascenso.Becas.IntegrationTests.Persistencia;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.EndToEnd;

/// <summary>Recorrido local de pagos por API y PostgreSQL; los MS externos son dobles.</summary>
[Collection(ColeccionExtremoAExtremo.Nombre)]
public sealed class DesembolsosExtremoAExtremoTests
{
    private readonly ExtremoAExtremoFixture _fixture;

    public DesembolsosExtremoAExtremoTests(ExtremoAExtremoFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task FallaDevuelveReintentaYConfirmaSinSuperarLaOferta()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            await inicio.SaveChangesAsync();
        }

        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        var otp = Substitute.For<IOtpClient>();
        otp.ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<TipoOperacionOTP>(), Arg.Any<string>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var autorizacion = call.ArgAt<Guid>(0);
                var usuario = call.ArgAt<Guid>(1);
                var operacion = call.ArgAt<TipoOperacionOTP>(2);
                var recursoTipo = call.ArgAt<string>(3);
                var recurso = call.ArgAt<Guid>(4);
                var payload = call.ArgAt<string>(5);
                return new ResultadoConsumoOtp(true, null, Guid.CreateVersion7(), autorizacion,
                    $"otp-{autorizacion:N}", CalculadorHuellaVinculacionOtp.Calcular(
                        autorizacion, usuario, operacion, recursoTipo, recurso, payload),
                    DateTimeOffset.UtcNow);
            });
        using var prg = WireMockServer.Start();
        const string snapshot = "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==";
        prg.Given(Request.Create().UsingGet()
                .WithPath($"/internal/v1/programas/{beca.ProgramaBecaId}/periodos/{beca.PeriodoVigenteActualId}/cuenta-institucional")
                .WithParam("costoMatriculaReferenciaId", beca.CostoMatriculaReferenciaSnapshotId.ToString()))
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                programaBecaId = beca.ProgramaBecaId,
                periodoAcademicoId = beca.PeriodoVigenteActualId,
                costoMatriculaReferenciaId = beca.CostoMatriculaReferenciaSnapshotId,
                universidadAliadaId = Guid.CreateVersion7(),
                vigente = true,
                numeroCuentaCifrado = snapshot
            }));
        using var httpPrg = new HttpClient { BaseAddress = new Uri(prg.Url!) };
        var fecha = new DateOnly(2026, 9, 1);
        var techo = beca.Oferta!.MontoOfertaPorPeriodo;
        var planes = Substitute.For<IPlanDesembolsoPrograma>();
        planes.ObtenerAsync(beca.ProgramaBecaId, beca.PeriodoVigenteActualId,
                Arg.Any<CancellationToken>())
            .Returns(new PlanDesembolsoPrograma(beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
                DestinatarioPago.Institucion, fecha, fecha, [new CuotaProgramada(1, fecha, 100m)]));
        using var fabricaBase = new FabricaApiExtremoAExtremo(_fixture);
        using var fabrica = fabricaBase.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IPlanDesembolsoPrograma>();
                servicios.AddSingleton(planes);
                servicios.RemoveAll<IMovimientoPresupuestoPrograma>();
                servicios.AddSingleton(movimientos);
                servicios.RemoveAll<IOtpClient>();
                servicios.AddSingleton(otp);
                servicios.RemoveAll<ICuentaInstitucionalPrograma>();
                servicios.AddScoped<ICuentaInstitucionalPrograma>(sp =>
                    new CuentaInstitucionalProgramaClient(httpPrg, sp.GetRequiredService<ICorrelacionContexto>()));
                servicios.RemoveAll<ICifradorCuentaBancaria>();
                servicios.AddSingleton<ICifradorCuentaBancaria>(
                    new CifradorCuentaBancariaAesGcm(Convert.ToBase64String(
                        RandomNumberGenerator.GetBytes(32))));
            }));
        using var financiero = fabrica.CreateClient();
        financiero.DefaultRequestHeaders.Add("X-Test-Roles", "ADMIN_FINANCIERO");
        financiero.DefaultRequestHeaders.Add("X-Test-Programas",
            beca.ProgramaBecaId.ToString());
        financiero.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");
        var rutaCalendario = $"/api/v1/becas/{beca.Id}/calendarios-desembolso";

        object SolicitudCalendario(decimal maximo, decimal monto) => new
        {
            periodoAcademicoId = beca.PeriodoVigenteActualId,
            frecuencia = "MENSUAL",
            destinatario = "INSTITUCION",
            montoMaximoAprobadoPeriodo = maximo,
            fechaInicio = fecha,
            fechaFin = fecha,
            cuotas = new[] { new { numeroCuota = 1, fechaProgramada = fecha, monto } }
        };

        foreach (var solicitud in new[]
        {
            SolicitudCalendario(techo + 1m, techo + 1m),
            SolicitudCalendario(techo, techo + 0.01m)
        })
        {
            using var exceso = await PostAsync(financiero, rutaCalendario, solicitud);
            await VerificarExcesoAsync(exceso);
        }

        foreach (var solicitud in new[]
        {
            SolicitudCalendario(techo - 1m, 100m),
            SolicitudCalendario(techo, 99m)
        })
        {
            using var conflicto = await PostAsync(financiero, rutaCalendario, solicitud);
            Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
        }

        using var programacion = await PostAsync(financiero, rutaCalendario,
            SolicitudCalendario(techo, 100m));
        Assert.Equal(HttpStatusCode.Created, programacion.StatusCode);
        var calendarioId = await programacion.Content.ReadFromJsonAsync<Guid>();
        var cuota = $"/api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/1";

        using (var exceso = await EjecutarCuotaAsync("REF-EXCESO", techo + 0.01m))
        {
            await VerificarExcesoAsync(exceso);
        }

        await EjecutarAsync("REF-FALLO", "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:Ag==");
        var fallida = await IncidenciaAsync("FALLIDO", "El banco rechazó el abono");
        await ResolverYReintentarAsync(fallida);
        await EjecutarAsync("REF-DEVOLUCION", null);
        var devuelta = await IncidenciaAsync("DEVUELTO", "El banco devolvió el abono");
        await ResolverYReintentarAsync(devuelta);
        // El formulario de desembolsos envía la cuenta vacía. El destino lo resuelve MS-PRG.
        await EjecutarAsync("REF-CONFIRMACION", string.Empty);
        var claveConfirmacion = $"e2e-confirmar-{Guid.CreateVersion7():N}";
        using (var confirmacion = await PostAsync(financiero, $"{cuota}/confirmar",
            new { codigoOtp = "123456" }, Guid.CreateVersion7(), claveConfirmacion))
        {
            Assert.Equal(HttpStatusCode.OK, confirmacion.StatusCode);
            Assert.Contains("PAGADO_CONFIRMADO",
                await confirmacion.Content.ReadAsStringAsync());
        }

        // El reintento del mismo comando debe reproducir la respuesta sin
        // volver a consumir OTP ni registrar otro movimiento contable.
        using (var replay = await PostAsync(financiero, $"{cuota}/confirmar",
            new { codigoOtp = "123456" }, Guid.CreateVersion7(), claveConfirmacion))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        }

        await otp.Received(1).ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
            TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Arg.Any<Guid>(),
            Arg.Any<string>(), "123456", Arg.Any<CancellationToken>());
        await movimientos.Received(1).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(item =>
                item.BecaId == beca.Id
                && item.Tipo == TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado
                && item.Monto == 100m), Arg.Any<CancellationToken>());
        await using var lectura = _fixture.CrearContexto();
        var intentos = await lectura.Desembolsos
            .Where(item => item.CalendarioDesembolsoId == calendarioId)
            .OrderBy(item => item.IntentosEjecucion).ToListAsync();
        Assert.Equal(3, intentos.Count);
        Assert.All(intentos, intento => Assert.Equal(snapshot, intento.CuentaBancariaDestinoSnapshot));
        Assert.Equal(EstadoDesembolso.Fallido, intentos[0].Estado);
        Assert.Equal(EstadoDesembolso.Devuelto, intentos[1].Estado);
        Assert.Equal(EstadoDesembolso.PagadoConfirmado, intentos[2].Estado);
        Assert.Equal(intentos[0].Id, intentos[1].DesembolsoOrigenReintentoId);
        Assert.Equal(intentos[1].Id, intentos[2].DesembolsoOrigenReintentoId);
        var persistida = await lectura.Becas.SingleAsync(item => item.Id == beca.Id);
        Assert.Equal(100m, persistida.MontoDesembolsadoPeriodoActual);

        static async Task VerificarExcesoAsync(HttpResponseMessage respuesta)
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("EXCEDE_OFERTA", problema.GetProperty("code").GetString());
        }

        Task<HttpResponseMessage> EjecutarCuotaAsync(string referencia, decimal monto, string? cuentaDestinoCifrada = null)
            => PostAsync(financiero, $"{cuota}/ejecucion", new
            {
                monto,
                fechaEjecucion = fecha,
                destinatario = "INSTITUCION",
                datosPagoBecarioId = (Guid?)null,
                cuentaDestinoCifrada,
                metodoPago = "TRANSFERENCIA_BANCARIA",
                referenciaBancaria = referencia
            });

        async Task EjecutarAsync(string referencia, string? cuentaDestinoCifrada)
        {
            using var respuesta = await EjecutarCuotaAsync(referencia, 100m, cuentaDestinoCifrada);
            Assert.True(respuesta.StatusCode == HttpStatusCode.OK,
                await respuesta.Content.ReadAsStringAsync());
        }

        async Task<Guid> IncidenciaAsync(string estado, string observacion)
        {
            using var respuesta = await PostAsync(financiero, $"{cuota}/incidencias",
                new { estado, motivo = "Rechazo bancario", observacionBanco = observacion });
            Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
            return await respuesta.Content.ReadFromJsonAsync<Guid>();
        }

        async Task ResolverYReintentarAsync(Guid incidenciaId)
        {
            using var resolucion = await PostAsync(financiero,
                $"{cuota}/incidencias/{incidenciaId}/resolver");
            Assert.Equal(HttpStatusCode.OK, resolucion.StatusCode);
            using var reintento = await PostAsync(financiero, $"{cuota}/reintentar");
            Assert.Equal(HttpStatusCode.OK, reintento.StatusCode);
        }
    }

    [Fact]
    public async Task ConfirmacionConcurrenteConRevocacionNoDuplicaMovimientos()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var fecha = DateOnly.FromDateTime(DateTime.UtcNow);
        var calendario = CalendarioDesembolso.Programar(beca.Id,
            beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 100m, fecha, fecha,
            [new CuotaProgramada(1, fecha, 100m)],
            DatosPrueba.CrearContextoOperacion());
        await using (var preparacion = _fixture.CrearContexto())
        {
            preparacion.Becas.Add(beca);
            preparacion.CalendariosDesembolso.Add(calendario);
            await preparacion.SaveChangesAsync();
        }

        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        var otp = Substitute.For<IOtpClient>();
        otp.ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<TipoOperacionOTP>(), Arg.Any<string>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var autorizacion = call.ArgAt<Guid>(0);
                var usuario = call.ArgAt<Guid>(1);
                var operacion = call.ArgAt<TipoOperacionOTP>(2);
                var recursoTipo = call.ArgAt<string>(3);
                var recurso = call.ArgAt<Guid>(4);
                var payload = call.ArgAt<string>(5);
                return new ResultadoConsumoOtp(true, null, Guid.CreateVersion7(), autorizacion,
                    $"otp-{autorizacion:N}", CalculadorHuellaVinculacionOtp.Calcular(
                        autorizacion, usuario, operacion, recursoTipo, recurso, payload),
                    DateTimeOffset.UtcNow);
            });
        using var baseFabrica = new FabricaApiExtremoAExtremo(_fixture);
        using var fabrica = baseFabrica.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IMovimientoPresupuestoPrograma>();
                servicios.AddSingleton(movimientos);
                servicios.RemoveAll<IOtpClient>();
                servicios.AddSingleton(otp);
                servicios.RemoveAll<ICuentaInstitucionalPrograma>();
                var cuenta = Substitute.For<ICuentaInstitucionalPrograma>();
                cuenta.ObtenerSnapshotCifradoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(),
                        Arg.Any<CancellationToken>())
                    .Returns("v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ==");
                servicios.AddSingleton(cuenta);
                servicios.RemoveAll<ICifradorCuentaBancaria>();
                servicios.AddSingleton<ICifradorCuentaBancaria>(
                    new CifradorCuentaBancariaAesGcm(Convert.ToBase64String(
                        RandomNumberGenerator.GetBytes(32))));
            }));
        using var coordinador = fabrica.CreateClient();
        coordinador.DefaultRequestHeaders.Add("X-Test-Roles", "COORDINADOR_PROGRAMA");
        coordinador.DefaultRequestHeaders.Add("X-Test-Programas", beca.ProgramaBecaId.ToString());
        coordinador.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");
        var cuota = $"/api/v1/becas/calendarios-desembolso/{calendario.Id}/cuotas/1";

        using (var ejecucion = await PostAsync(coordinador, $"{cuota}/ejecucion", new
        {
            monto = 100m,
            fechaEjecucion = fecha,
            destinatario = "INSTITUCION",
            datosPagoBecarioId = (Guid?)null,
            metodoPago = "TRANSFERENCIA_BANCARIA",
            referenciaBancaria = "REF-CONCURRENCIA"
        }))
            Assert.Equal(HttpStatusCode.OK, ejecucion.StatusCode);

        var confirmacion = PostAsync(coordinador, $"{cuota}/confirmar",
            new { codigoOtp = "123456" }, Guid.CreateVersion7());
        var revocacion = PostAsync(coordinador, $"/api/v1/becas/{beca.Id}/revocar",
            new { justificacion = "Revocacion concurrente documentada", codigoOtp = "123456" },
            Guid.CreateVersion7());
        var respuestas = await Task.WhenAll(confirmacion, revocacion);
        foreach (var respuesta in respuestas)
        {
            using (respuesta)
                Assert.Contains(respuesta.StatusCode,
                    new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        }

        await using var lectura = _fixture.CrearContexto();
        var estadoBeca = await lectura.Becas.Where(item => item.Id == beca.Id)
            .Select(item => item.Estado).SingleAsync();
        var estadoCuota = await lectura.Desembolsos
            .Where(item => item.CalendarioDesembolsoId == calendario.Id)
            .Select(item => item.Estado).SingleAsync();
        Assert.Contains(estadoBeca, new[] { EstadoBeca.Activa, EstadoBeca.Revocada });
        // Una cuota que ya estaba en ejecución no se transforma artificialmente
        // en cancelada por la revocación; las cuotas futuras sí se cancelan.
        Assert.Contains(estadoCuota, new[]
        {
            EstadoDesembolso.EnProceso,
            EstadoDesembolso.PagadoConfirmado,
            EstadoDesembolso.Cancelado
        });

        var registrados = movimientos.ReceivedCalls()
            .Select(llamada => llamada.GetArguments().FirstOrDefault())
            .OfType<MovimientoPresupuestoPrograma>()
            .ToArray();
        Assert.InRange(registrados.Count(item =>
            item.Tipo == TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado), 0, 1);
        Assert.InRange(registrados.Count(item =>
            item.Tipo == TipoMovimientoPresupuestoPrograma.Revocacion), 0, 1);
        Assert.InRange(otp.ReceivedCalls().Count(), 0, 2);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente,
        string ruta, object? contenido = null, Guid? otpId = null,
        string? claveIdempotencia = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta);
        solicitud.Headers.Add("Idempotency-Key",
            claveIdempotencia ?? Guid.CreateVersion7().ToString());
        if (otpId.HasValue)
            solicitud.Headers.Add("X-Autorizacion-OTP-Id", otpId.Value.ToString());
        if (contenido is not null)
            solicitud.Content = JsonContent.Create(contenido);
        return await cliente.SendAsync(solicitud);
    }
}
