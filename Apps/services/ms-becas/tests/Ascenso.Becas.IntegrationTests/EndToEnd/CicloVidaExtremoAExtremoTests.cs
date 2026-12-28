using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Infrastructure.Adapters.Seguridad;
using Ascenso.Becas.IntegrationTests.Persistencia;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.EndToEnd;

/// <summary>
/// Recorre el ciclo local mediante API y PostgreSQL. Los acuses externos son
/// dobles: no demuestran el movimiento real en MS-PRG ni el consumo en MS-PLT.
/// </summary>
[Collection(ColeccionExtremoAExtremo.Nombre)]
public sealed class CicloVidaExtremoAExtremoTests
{
    private readonly ExtremoAExtremoFixture _fixture;

    public CicloVidaExtremoAExtremoTests(ExtremoAExtremoFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task SuspensionReanudacionYRevocacionConservanCuotasYSaldoLocal()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var saldoPendiente = beca.MontoComprometidoPeriodoActual;
        var inicio = DateOnly.FromDateTime(DateTime.UtcNow);
        var calendario = CalendarioDesembolso.Programar(beca.Id,
            beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario, 200m, inicio, inicio.AddMonths(1),
            [new CuotaProgramada(1, inicio, 100m),
                new CuotaProgramada(2, inicio.AddMonths(1), 100m)],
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
                servicios.RemoveAll<ICifradorCuentaBancaria>();
                servicios.AddSingleton<ICifradorCuentaBancaria>(
                    new CifradorCuentaBancariaAesGcm(Convert.ToBase64String(
                        RandomNumberGenerator.GetBytes(32))));
            }));
        using var coordinador = fabrica.CreateClient();
        coordinador.DefaultRequestHeaders.Add("X-Test-Roles", "COORDINADOR_PROGRAMA");
        coordinador.DefaultRequestHeaders.Add("X-Test-Programas",
            beca.ProgramaBecaId.ToString());
        coordinador.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");

        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{beca.Id}/suspender", new
            {
                motivo = "Suspensión temporal documentada",
                requisitosParaReanudar = "Presentar constancia de continuidad",
                fechaInicio = inicio,
                fechaRevision = inicio.AddDays(30),
                esIndefinida = false,
                justificacion = "Coordinación aprobó la suspensión temporal"
            }))
            await ExigirAsync(respuesta, HttpStatusCode.OK);

        await VerificarAsync(EstadoBeca.Suspendida, EstadoDesembolso.Suspendido);
        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/calendarios-desembolso/{calendario.Id}/cuotas/1/ejecucion",
            new
            {
                monto = 100m,
                fechaEjecucion = inicio,
                destinatario = "BECARIO",
                cuentaDestinoCifrada = "cuenta-prueba-cifrada",
                datosPagoBecarioId = Guid.CreateVersion7(),
                metodoPago = "TRANSFERENCIA_BANCARIA",
                referenciaBancaria = "REF-SUSPENDIDA"
            }))
            await ExigirAsync(respuesta, HttpStatusCode.Conflict);
        await VerificarAsync(EstadoBeca.Suspendida, EstadoDesembolso.Suspendido);

        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{beca.Id}/reanudar",
            new { justificacion = "Constancia revisada y aprobada" }))
            await ExigirAsync(respuesta, HttpStatusCode.OK);
        await VerificarAsync(EstadoBeca.Activa, EstadoDesembolso.Programado);

        var autorizacionOtpId = Guid.CreateVersion7();
        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{beca.Id}/revocar",
            new
            {
                justificacion = "Incumplimiento definitivo documentado",
                codigoOtp = "123456"
            }, autorizacionOtpId))
            await ExigirAsync(respuesta, HttpStatusCode.OK);
        await VerificarAsync(EstadoBeca.Revocada, EstadoDesembolso.Cancelado);

        var tipos = movimientos.ReceivedCalls()
            .Where(llamada => llamada.GetArguments().Length > 0)
            .Select(llamada => llamada.GetArguments()[0])
            .OfType<MovimientoPresupuestoPrograma>()
            .Select(item => item.Tipo).ToArray();
        Assert.Equal([TipoMovimientoPresupuestoPrograma.Suspension,
            TipoMovimientoPresupuestoPrograma.Reanudacion,
            TipoMovimientoPresupuestoPrograma.Revocacion], tipos);
        await movimientos.Received(3).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(item =>
                item.BecaId == beca.Id && item.Monto == saldoPendiente
                && !string.IsNullOrWhiteSpace(item.ClaveIdempotencia)),
            Arg.Any<CancellationToken>());
        await otp.Received(1).ConsumirAsync(autorizacionOtpId,
            Arg.Any<Guid>(), TipoOperacionOTP.RevocarBeca,
            "BECA", beca.Id, Arg.Any<string>(), "123456",
            Arg.Any<CancellationToken>());
        var revocacion = Assert.Single(baseFabrica.Outbox.Eventos
            .OfType<BecaRevocadaDefinitivamenteEvento>());
        var finalizacion = Assert.Single(baseFabrica.Outbox.Mensajes
            .OfType<Ascenso.Contratos.Auditoria.EventoIntegracion<Ascenso.Contratos.Auditoria.HechoReportable>>(),
            mensaje => mensaje.Payload.TipoHecho == "BECA_FINALIZADA");
        Assert.Equal(revocacion.EventId, finalizacion.EventId);
        Assert.Equal(beca.Id, finalizacion.Payload.BecaId);
        Assert.Null(finalizacion.Payload.PostulanteEstudianteId);

        async Task VerificarAsync(EstadoBeca estadoBeca, EstadoDesembolso estadoCuota)
        {
            await using var lectura = _fixture.CrearContexto();
            Assert.Equal(estadoBeca, (await lectura.Becas
                .SingleAsync(item => item.Id == beca.Id)).Estado);
            var cuotas = await lectura.Desembolsos
                .Where(item => item.CalendarioDesembolsoId == calendario.Id)
                .ToArrayAsync();
            Assert.Equal(2, cuotas.Length);
            Assert.All(cuotas, item => Assert.Equal(estadoCuota, item.Estado));
            Assert.Equal(0m, (await lectura.Becas
                .SingleAsync(item => item.Id == beca.Id)).MontoDesembolsadoPeriodoActual);
        }
    }

    [Fact]
    public async Task TransicionesInvalidasResponden409SinDoblesDeServiciosExternos()
    {
        var activa = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var suspendida = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var contextoSuspension = DatosPrueba.CrearContextoOperacion();
        suspendida.Suspender(TipoSuspensionBeca.Manual,
            "Suspensión previa documentada", "Presentar constancia",
            new DateOnly(2026, 9, 1), null, true,
            new ContextoOperacion(contextoSuspension.UsuarioAutorId,
                Guid.CreateVersion7(), contextoSuspension.Fecha,
                "Suspensión previa aprobada por coordinación"));
        var concluida = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var contextoConclusion = DatosPrueba.CrearContextoOperacion();
        concluida.Concluir(new ContextoOperacion(contextoConclusion.UsuarioAutorId,
            Guid.CreateVersion7(), contextoConclusion.Fecha,
            "Conclusión documentada antes de revocación"));

        await using (var preparacion = _fixture.CrearContexto())
        {
            preparacion.Becas.AddRange(activa, suspendida, concluida);
            await preparacion.SaveChangesAsync();
        }

        using var fabrica = new FabricaApiExtremoAExtremo(_fixture);
        using var coordinador = fabrica.CreateClient();
        coordinador.DefaultRequestHeaders.Add("X-Test-Roles", "COORDINADOR_PROGRAMA");
        coordinador.DefaultRequestHeaders.Add("X-Test-Programas",
            string.Join(",", activa.ProgramaBecaId.ToString(),
                suspendida.ProgramaBecaId.ToString(), concluida.ProgramaBecaId.ToString()));
        coordinador.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");

        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{suspendida.Id}/suspender", new
            {
                motivo = "Segunda suspensión",
                requisitosParaReanudar = "Presentar constancia vigente",
                fechaInicio = new DateOnly(2026, 9, 1),
                fechaRevision = (DateOnly?)null,
                esIndefinida = true,
                justificacion = "Se intenta duplicar la suspensión vigente"
            }))
            await ExigirAsync(respuesta, HttpStatusCode.Conflict);

        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{activa.Id}/reanudar",
            new { justificacion = "La beca no está suspendida" }))
            await ExigirAsync(respuesta, HttpStatusCode.Conflict);

        using (var respuesta = await PostAsync(coordinador,
            $"/api/v1/becas/{concluida.Id}/revocar",
            new { justificacion = "La beca ya está concluida", codigoOtp = "123456" },
            Guid.CreateVersion7()))
            await ExigirAsync(respuesta, HttpStatusCode.Conflict);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente,
        string ruta, object contenido, Guid? autorizacionOtpId = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = JsonContent.Create(contenido)
        };
        solicitud.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
        if (autorizacionOtpId is Guid id)
            solicitud.Headers.Add("X-Autorizacion-OTP-Id", id.ToString());
        return await cliente.SendAsync(solicitud);
    }

    private static async Task ExigirAsync(HttpResponseMessage respuesta,
        HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == esperado,
            $"Se esperaba {(int)esperado} y se recibió {(int)respuesta.StatusCode}: {cuerpo}");
    }
}
