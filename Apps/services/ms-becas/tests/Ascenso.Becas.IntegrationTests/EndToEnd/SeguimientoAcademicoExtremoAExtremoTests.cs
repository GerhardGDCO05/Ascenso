using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Becas.Api.Contexto;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.IntegrationTests.Persistencia;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.EndToEnd;

/// <summary>Recorrido local: API, casos de uso, PostgreSQL y eventos capturados.</summary>
[Collection(ColeccionExtremoAExtremo.Nombre)]
public sealed class SeguimientoAcademicoExtremoAExtremoTests
{
    private readonly ExtremoAExtremoFixture _fixture;

    public SeguimientoAcademicoExtremoAExtremoTests(ExtremoAExtremoFixture fixture)
        => _fixture = fixture;

    [Theory]
    [InlineData(ConsecuenciaPermanencia.LlamadoAtencion, EstadoBeca.Activa, true, true)]
    [InlineData(ConsecuenciaPermanencia.Suspension, EstadoBeca.Activa, false, false)]
    [InlineData(ConsecuenciaPermanencia.LlamadoAtencion, EstadoBeca.Activa, false, true)]
    [InlineData(ConsecuenciaPermanencia.Suspension, EstadoBeca.Suspendida, false, true)]
    [InlineData(ConsecuenciaPermanencia.Revocacion, EstadoBeca.Revocada, false, true)]
    public async Task ReporteTardioEvaluacionYConsecuenciaConservanEstadoYEventos(
        ConsecuenciaPermanencia consecuencia, EstadoBeca estadoFinal, bool cumple, bool confirmar)
    {
        var contextoOperacion = DatosPrueba.CrearContextoOperacion();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = Beca.CrearOtorgada(datos, contextoOperacion);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            CondicionesSnapshot = new CondicionesPermanencia(
                13m, 4, 1, 40, consecuencia)
        }, contextoOperacion);
        beca.AceptarOferta(oferta.Id, contextoOperacion);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var calendario = CalendarioDesembolso.Programar(beca.Id,
            beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Semestral,
            DestinatarioPago.Institucion, 1500m, hoy,
            hoy.AddDays(20), [new CuotaProgramada(1, hoy.AddDays(10), 1500m)],
            contextoOperacion);
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.CalendariosDesembolso.Add(calendario);
            await escritura.SaveChangesAsync();
        }

        var plazo = Substitute.For<ICalendarioAcademicoPrograma>();
        plazo.ObtenerFechaLimiteReporteAsync(beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns(hoy.AddDays(-1));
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
        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        var outbox = new OutboxExtremoAExtremo();
        using var baseFabrica = new FabricaApiExtremoAExtremo(_fixture);
        using var fabrica = baseFabrica.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                Reemplazar(servicios, plazo);
                Reemplazar(servicios, otp);
                Reemplazar(servicios, movimientos);
                Reemplazar<IOutboxBeca>(servicios, outbox);
                Reemplazar<IAlmacenamientoArchivos>(servicios, new AlmacenHonesto());
                servicios.RemoveAll<IContextoOperacionActual>();
                servicios.AddScoped<IContextoOperacionActual>(proveedor =>
                    new ContextoConIp(proveedor.GetRequiredService<IHttpContextAccessor>()));
            }));
        using var becario = Cliente(fabrica, "BECARIO", datos.PostulanteEstudianteId);
        using var coordinador = Cliente(fabrica, "COORDINADOR_PROGRAMA",
            programaId: beca.ProgramaBecaId, dosFactores: true);

        using var formulario = FormularioReporte(beca, cumple);
        using var respuestaReporte = await PostAsync(becario,
            $"/api/v1/becas/{beca.Id}/reportes-academicos", formulario);
        await ExigirAsync(respuestaReporte, HttpStatusCode.Created);
        var reporte = await respuestaReporte.Content.ReadFromJsonAsync<ReporteAcademicoDto>();
        Assert.NotNull(reporte);
        Assert.True(reporte.EntregaTardia);

        using var respuestaEvaluacion = await PostAsync(coordinador,
            $"/api/v1/becas/{beca.Id}/reportes-academicos/{reporte.Id}/evaluaciones");
        await ExigirAsync(respuestaEvaluacion, HttpStatusCode.OK);
        var rutaConfirmacion =
            $"/api/v1/becas/{beca.Id}/reportes-academicos/{reporte.Id}/evaluaciones/confirmacion";
        using var respuestaBecario = await PostAsync(becario, rutaConfirmacion,
            JsonContent.Create(new
            {
                confirmar = true,
                motivoDecision = "Incumplimiento académico verificado",
                siguientePasoBecario = "Notificar y corregir la situación"
            }));
        await ExigirAsync(respuestaBecario, HttpStatusCode.Forbidden);
        using var respuestaConfirmacion = await PostAsync(coordinador,
            rutaConfirmacion, JsonContent.Create(new
            {
                confirmar,
                motivoDecision = "Resultado académico revisado",
                siguientePasoBecario = "Consultar con coordinación"
            }));
        await ExigirAsync(respuestaConfirmacion, HttpStatusCode.OK);

        using var respuestaConsecuencia = await PostAsync(coordinador,
            $"/api/v1/becas/{beca.Id}/reportes-academicos/{reporte.Id}/consecuencia",
            JsonContent.Create(new
            {
                codigoOtp = consecuencia == ConsecuenciaPermanencia.Revocacion
                ? "123456" : null
            }), consecuencia == ConsecuenciaPermanencia.Revocacion
                ? Guid.CreateVersion7() : null);
        var aplica = confirmar && !cumple;
        await ExigirAsync(respuestaConsecuencia, aplica ? HttpStatusCode.OK : HttpStatusCode.Conflict);

        var rutaLectura = $"/api/v1/becas/{beca.Id}/reportes-academicos/{reporte.Id}/evaluacion";
        var visible = await becario.GetFromJsonAsync<EvaluacionPermanenciaDto>(rutaLectura);
        Assert.NotNull(visible);
        Assert.Equal(cumple, visible.CumpleCondiciones);
        Assert.Equal(4, visible.DetalleCondiciones.Count);
        Assert.Equal(cumple ? 0 : 1, visible.DetalleCondiciones.Count(c => !c.Cumple));
        Assert.Equal("Consultar con coordinación", visible.SiguientePasoBecario);
        Assert.Equal(confirmar ? EstadoConsecuencia.Confirmada : EstadoConsecuencia.Rechazada,
            visible.EstadoConfirmacion);
        Assert.Equal(aplica ? consecuencia : (ConsecuenciaPermanencia?)null, visible.ConsecuenciaAplicada);
        using var ajeno = Cliente(fabrica, "BECARIO", Guid.CreateVersion7());
        using var sinPermiso = await ajeno.GetAsync(rutaLectura);
        Assert.Equal(HttpStatusCode.Forbidden, sinPermiso.StatusCode);

        await using var lectura = _fixture.CrearContexto();
        var becaFinal = await new BecaRepository(lectura).ObtenerPorIdAsync(beca.Id);
        var reporteFinal = await lectura.ReportesAcademicos
            .Include(item => item.Evaluacion).SingleAsync(item => item.Id == reporte.Id);
        var calendarioFinal = await new CalendarioDesembolsoRepository(lectura)
            .ObtenerPorBecaYPeriodoAsync(beca.Id, beca.PeriodoVigenteActualId);
        Assert.Equal(estadoFinal, becaFinal!.Estado);
        Assert.Equal(visible.ConsecuenciaAplicada, reporteFinal.Evaluacion!.ConsecuenciaAplicada);
        Assert.True(reporteFinal.EntregaTardia);
        Assert.Equal(estadoFinal switch
        {
            EstadoBeca.Revocada => EstadoDesembolso.Cancelado,
            EstadoBeca.Suspendida => EstadoDesembolso.Suspendido,
            _ => EstadoDesembolso.Programado
        },
            Assert.Single(calendarioFinal!.Desembolsos).Estado);
        Assert.Contains(outbox.Eventos, evento => evento is ReporteAcademicoEntregadoEvento);
        Assert.Contains(outbox.Eventos, evento => evento is EvaluacionPermanenciaRegistradaEvento);
        Assert.Equal(aplica ? 1 : 0, outbox.Eventos.OfType<ConsecuenciaPermanenciaAplicadaEvento>().Count());
        if (estadoFinal == EstadoBeca.Activa)
        {
            Assert.Empty(outbox.Eventos.OfType<HistorialEstadoBecaRegistradoEvento>());
            Assert.Empty(movimientos.ReceivedCalls());
            Assert.Empty(otp.ReceivedCalls());
            return;
        }

        Assert.Contains(outbox.Eventos, evento => evento is HistorialEstadoBecaRegistradoEvento);
        await movimientos.Received(1).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(item => item.BecaId == beca.Id
                && item.Tipo == (consecuencia == ConsecuenciaPermanencia.Revocacion
                    ? TipoMovimientoPresupuestoPrograma.Revocacion
                    : TipoMovimientoPresupuestoPrograma.Suspension)),
            Arg.Any<CancellationToken>());
        await otp.Received(consecuencia == ConsecuenciaPermanencia.Revocacion ? 1 : 0)
            .ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                TipoOperacionOTP.RevocarBeca, "BECA", beca.Id,
                Arg.Any<string>(), "123456", Arg.Any<CancellationToken>());
    }

    private static HttpClient Cliente(WebApplicationFactory<Program> fabrica,
        string rol, Guid? postulanteId = null, Guid? programaId = null,
        bool dosFactores = false)
    {
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add("X-Test-Roles", rol);
        if (postulanteId.HasValue)
            cliente.DefaultRequestHeaders.Add("X-Test-Postulante", postulanteId.Value.ToString());
        if (programaId.HasValue)
            cliente.DefaultRequestHeaders.Add("X-Test-Programas", programaId.Value.ToString());
        if (dosFactores)
            cliente.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");
        return cliente;
    }

    private static MultipartFormDataContent FormularioReporte(Beca beca, bool cumple)
    {
        var pdf = "%PDF-1.7 notas del periodo"u8.ToArray();
        var formulario = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(pdf);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(archivo, "archivo", "notas.pdf");
        formulario.Add(new StringContent(beca.PeriodoVigenteActualId.ToString()), "periodoAcademicoId");
        formulario.Add(new StringContent(cumple ? "13" : "12"), "promedioPeriodo");
        formulario.Add(new StringContent("5"), "materiasAprobadas");
        formulario.Add(new StringContent("0"), "materiasReprobadas");
        formulario.Add(new StringContent("0"), "materiasCursando");
        formulario.Add(new StringContent("20"), "creditosAprobados");
        formulario.Add(new StringContent("40"), "horasServicioCumplidas");
        formulario.Add(new StringContent("https://archivos.prueba/servicio.pdf"), "urlComprobanteServicio");
        formulario.Add(new StringContent(new string('b', 64)), "hashComprobanteServicioSha256");
        formulario.Add(new StringContent("MATRICULADO"), "estadoMatricula");
        formulario.Add(new StringContent(Guid.CreateVersion7().ToString()), "universidadAliadaId");
        formulario.Add(new StringContent(Convert.ToHexString(SHA256.HashData(pdf))), "hashSha256");
        return formulario;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente,
        string ruta, HttpContent? contenido = null, Guid? otpId = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = contenido
        };
        solicitud.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
        if (otpId.HasValue)
            solicitud.Headers.Add("X-Autorizacion-OTP-Id", otpId.Value.ToString());
        return await cliente.SendAsync(solicitud);
    }

    private static async Task ExigirAsync(HttpResponseMessage respuesta,
        HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == esperado,
            $"Se esperaba {(int)esperado} y se recibió {(int)respuesta.StatusCode}: {cuerpo}");
    }

    private static void Reemplazar<T>(IServiceCollection servicios, T instancia)
        where T : class
    {
        servicios.RemoveAll<T>();
        servicios.AddSingleton(instancia);
    }

    private sealed class ContextoConIp : IContextoOperacionActual
    {
        private readonly ContextoOperacionHttp _http;

        public ContextoConIp(IHttpContextAccessor accesor)
            => _http = new ContextoOperacionHttp(accesor);

        public Guid? UsuarioId => _http.UsuarioId;
        public string CorrelationId => _http.CorrelationId;
        public string? DireccionIp => _http.DireccionIp ?? "127.0.0.1";
        public Guid? AutorizacionOtpId => _http.AutorizacionOtpId;
    }

    private sealed class AlmacenHonesto : IAlmacenamientoArchivos
    {
        public async Task<ArchivoAlmacenado> SubirAsync(Stream contenido,
            string tipoMime, string rutaLogica,
            CancellationToken cancellationToken = default)
        {
            using var memoria = new MemoryStream();
            await contenido.CopyToAsync(memoria, cancellationToken);
            return new ArchivoAlmacenado($"gs://archivos-prueba/{rutaLogica}",
                Convert.ToHexString(SHA256.HashData(memoria.ToArray())),
                memoria.Length);
        }

        public Task EliminarAsync(string url,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<string> ResolverUrlLecturaAsync(string referencia,
            CancellationToken cancellationToken = default) => Task.FromResult(referencia);
    }
}
