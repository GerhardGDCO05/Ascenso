using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Becas.Api.Contexto;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.ConfirmarEvaluacionPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Pausas.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.UnidadDeTrabajo;
using Ascenso.Becas.Infrastructure.Adapters.Seguridad;
using Ascenso.Contratos.Auditoria;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.EndToEnd;

/// <summary>
/// Un solo recorrido de la misma cadena con PostgreSQL real. Los servicios
/// propietarios se simulan por puertos y WireMock; no acredita su aceptación.
/// </summary>
[Collection(ColeccionExtremoAExtremo.Nombre)]
public sealed class CicloBecaCompletoLocalTests
{
    private readonly ExtremoAExtremoFixture _fixture;

    public CicloBecaCompletoLocalTests(ExtremoAExtremoFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task OtorgamientoPagoSuspensionReporteRenovacionYPausaConservanLaCadena()
    {
        // Todo el ciclo usa el mismo calendario, incluso si el runner cambia de día en UTC.
        var fechaOperacion = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(_ => fechaOperacion);
        var inicio = OtorgamientoExtremoAExtremoTests.NuevoEscenario();
        new OtorgamientoExtremoAExtremoTests(_fixture)
            .ConfigurarStubs(inicio, requiereCompromisoFirmado: true, ahora: fechaOperacion);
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
                    fechaOperacion);
            });
        var calendarioAcademico = Substitute.For<ICalendarioAcademicoPrograma>();
        calendarioAcademico.ObtenerFechaLimiteReporteAsync(inicio.ProgramaId,
                inicio.PeriodoId, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2026, 12, 31));

        using var baseFabrica = new FabricaApiExtremoAExtremo(_fixture);
        using var primera = baseFabrica.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                Sustituir(servicios, movimientos, otp, calendarioAcademico);
                Reemplazar(servicios, reloj);
                servicios.RemoveAll<IAlmacenamientoArchivos>();
                servicios.AddSingleton<IAlmacenamientoArchivos, AlmacenHonesto>();
            }));
        using var coordinador = Cliente(primera, "COORDINADOR_PROGRAMA",
            programaId: inicio.ProgramaId, dosFactores: true);
        var oferta = await OtorgamientoExtremoAExtremoTests.EmitirAsync(
            coordinador, inicio.PostulacionId);
        coordinador.DefaultRequestHeaders.Remove("Idempotency-Key");
        using var postulante = Cliente(primera, "POSTULANTE",
            postulanteId: inicio.EstudianteId);
        await ExigirAsync(await PostAsync(postulante,
            $"/api/v1/becas/ofertas/{oferta.OfertaId}/aceptar"), HttpStatusCode.OK);
        using var becario = Cliente(primera, "BECARIO", postulanteId: inicio.EstudianteId);

        var pdf = "%PDF-1.7 prueba de compromiso"u8.ToArray();
        using (var formulario = FormularioPdf(pdf, "archivo", "compromiso.pdf"))
        using (var respuesta = await PostFormularioAsync(becario,
            $"/api/v1/becas/{oferta.BecaId}/compromisos", formulario))
        {
            await ExigirAsync(respuesta, HttpStatusCode.Created);
            var compromiso = await respuesta.Content.ReadFromJsonAsync<CompromisoCargadoDto>();
            Assert.NotNull(compromiso);
            await ExigirAsync(await PostAsync(coordinador,
                $"/api/v1/becas/compromisos/{compromiso.CompromisoId}/revision",
                new { aprobar = true, observaciones = "Firma conforme" }),
                HttpStatusCode.OK);
        }

        Guid calendarioId;
        await using (var lectura = _fixture.CrearContexto())
        {
            calendarioId = (await lectura.CalendariosDesembolso
                .SingleAsync(item => item.BecaId == oferta.BecaId)).Id;
        }
        var otpId = Guid.CreateVersion7();
        using var financiero = Cliente(primera, "ADMIN_FINANCIERO",
            programaId: inicio.ProgramaId, dosFactores: true);
        using (var respuesta = await PostAsync(financiero,
            $"/api/v1/becas/{oferta.BecaId}/datos-pago",
            new
            {
                nombreBanco = "Banco de prueba",
                codigoBanco = "0102",
                tipoCuenta = "AHORRO",
                numeroCuenta = "12345678901234567890",
                documentoTitular = "12345678",
                codigoOtp = "123456"
            }, otpId))
        {
            await ExigirAsync(respuesta, HttpStatusCode.Created);
            var datosPagoId = await respuesta.Content.ReadFromJsonAsync<Guid>();
            var fecha = DateOnly.FromDateTime(fechaOperacion.UtcDateTime);
            await ExigirAsync(await PostAsync(financiero,
                $"/api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/1/ejecucion",
                new
                {
                    monto = 100m,
                    fechaEjecucion = fecha,
                    destinatario = "BECARIO",
                    datosPagoBecarioId = datosPagoId,
                    cuentaDestinoCifrada = "",
                    metodoPago = "TRANSFERENCIA_BANCARIA",
                    referenciaBancaria = "REF-CICLO-COMPLETO"
                }), HttpStatusCode.OK);
        }
        await ExigirAsync(await PostAsync(financiero,
            $"/api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/1/confirmar",
            new { codigoOtp = "123456" }, Guid.CreateVersion7()), HttpStatusCode.OK);

        await ExigirAsync(await PostAsync(coordinador,
            $"/api/v1/becas/{oferta.BecaId}/suspender",
            new
            {
                motivo = "Revisión temporal de la continuidad académica",
                requisitosParaReanudar = "Presentar documentación actualizada",
                fechaInicio = DateOnly.FromDateTime(fechaOperacion.UtcDateTime),
                fechaRevision = (DateOnly?)null,
                esIndefinida = true,
                justificacion = "Revisión temporal solicitada por coordinación"
            }),
            HttpStatusCode.OK);
        await ExigirAsync(await PostAsync(coordinador,
            $"/api/v1/becas/{oferta.BecaId}/reanudar",
            new { justificacion = "Documentación revisada y aprobada" }), HttpStatusCode.OK);

        var notas = "%PDF-1.7 comprobante de notas"u8.ToArray();
        using var formularioReporte = FormularioPdf(notas, "archivo", "notas.pdf");
        formularioReporte.Add(new StringContent(inicio.PeriodoId.ToString()), "periodoAcademicoId");
        formularioReporte.Add(new StringContent("17"), "promedioPeriodo");
        formularioReporte.Add(new StringContent("5"), "materiasAprobadas");
        formularioReporte.Add(new StringContent("0"), "materiasReprobadas");
        formularioReporte.Add(new StringContent("0"), "materiasCursando");
        formularioReporte.Add(new StringContent("20"), "creditosAprobados");
        formularioReporte.Add(new StringContent("40"), "horasServicioCumplidas");
        formularioReporte.Add(new StringContent("https://archivos.prueba/servicio.pdf"),
            "urlComprobanteServicio");
        formularioReporte.Add(new StringContent(new string('b', 64)),
            "hashComprobanteServicioSha256");
        formularioReporte.Add(new StringContent("MATRICULADO"), "estadoMatricula");
        formularioReporte.Add(new StringContent(inicio.UniversidadId.ToString()), "universidadAliadaId");
        formularioReporte.Add(new StringContent(Convert.ToHexString(SHA256.HashData(notas))), "hashSha256");
        using var respuestaReporte = await PostFormularioAsync(becario,
            $"/api/v1/becas/{oferta.BecaId}/reportes-academicos", formularioReporte);
        await ExigirAsync(respuestaReporte, HttpStatusCode.Created);
        var reporte = await respuestaReporte.Content.ReadFromJsonAsync<ReporteAcademicoDto>();
        Assert.NotNull(reporte);
        await ExigirAsync(await PostAsync(coordinador,
            $"/api/v1/becas/{oferta.BecaId}/reportes-academicos/{reporte.Id}/evaluaciones"),
            HttpStatusCode.OK);
        await using (var escritura = _fixture.CrearContexto())
        {
            var autor = Substitute.For<IContextoOperacionActual>();
            autor.UsuarioId.Returns(Guid.CreateVersion7());
            autor.CorrelationId.Returns(Guid.CreateVersion7().ToString());
            var confirmacion = new ConfirmarEvaluacionPermanenciaHandler(
                new ReporteAcademicoRepository(escritura),
                new UnidadDeTrabajo(escritura), autor, reloj);
            await confirmacion.HandleAsync(new ConfirmarEvaluacionPermanenciaCommand(
                reporte.Id, true, "Cumple requisitos del periodo",
                "Solicitar renovación del siguiente periodo"));
        }

        var periodoNuevo = Guid.CreateVersion7();
        calendarioAcademico.ObtenerFechaLimiteReporteAsync(inicio.ProgramaId,
                periodoNuevo, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2027, 6, 30));
        var programas = Substitute.For<IProgramasClient>();
        programas.ReservarAsync(inicio.ProgramaId,
                Arg.Any<SolicitudReservaPresupuesto>(), Arg.Any<CancellationToken>())
            .Returns(new ResultadoReservaPresupuesto(Guid.CreateVersion7(),
                "PENDIENTE", 1600m, 0, new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero)));
        var planes = Substitute.For<IPlanNuevoPeriodoPrograma>();
        planes.ObtenerAsync(inicio.ProgramaId, periodoNuevo, Arg.Any<CancellationToken>())
            .Returns(new PlanNuevoPeriodo(inicio.ProgramaId, periodoNuevo,
                Guid.CreateVersion7(), 1600m,
                new PoliticaCobertura(TipoCobertura.Parcial, 100m, 0m, "USD"),
                new CondicionesPermanencia(13m, 4, 1, 40,
                    ConsecuenciaPermanencia.LlamadoAtencion),
                false, false, null, FrecuenciaDesembolso.Semestral,
                DestinatarioPago.Becario, new DateOnly(2027, 1, 1),
                new DateOnly(2027, 6, 30),
                [new CuotaProgramada(1, new DateOnly(2027, 1, 15), 1600m)],
                "Programa de becas E2E", true));
        var ventanaOficial = new VentanaRenovacionPrograma(new DateOnly(2026, 12, 1),
                new DateOnly(2026, 12, 31), true, false);
        var ventanas = Substitute.For<IVentanaRenovacionPrograma>();
        ventanas.ObtenerAsync(inicio.ProgramaId, periodoNuevo,
                Arg.Any<CancellationToken>())
            .Returns(ventanaOficial);
        var siguientes = Substitute.For<IPeriodoSiguienteRenovacionPrograma>();
        siguientes.ObtenerAsync(inicio.ProgramaId, inicio.PeriodoId,
            Arg.Any<CancellationToken>()).Returns(new PeriodoSiguienteRenovacionPrograma(
                inicio.ProgramaId, inicio.PeriodoId, periodoNuevo, ventanaOficial));
        var presupuesto = Substitute.For<IPresupuestoRenovacionPrograma>();
        presupuesto.TieneDisponibilidadAsync(inicio.ProgramaId, periodoNuevo,
                1600m, Arg.Any<decimal?>(), Arg.Any<CancellationToken>()).Returns(true);
        var periodos = Substitute.For<IPeriodosAcademicosClient>();
        var actualId = inicio.PeriodoId;
        periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new ResultadoPeriodoAcademico(actualId, "2026-2",
                "Periodo actual", 2, new DateOnly(2026, 7, 1),
                new DateOnly(2027, 6, 30), "ACTIVO", true));
        var politicaPausa = Substitute.For<IConfiguracionPausaPrograma>();
        politicaPausa.ObtenerAsync(inicio.ProgramaId, periodoNuevo,
                Arg.Any<CancellationToken>()).Returns(new ConfiguracionPausaPrograma(2));
        fechaOperacion = new DateTimeOffset(2026, 12, 30, 12, 0, 0,
            TimeSpan.Zero);
        using var servidor = WireMockServer.Start();
        using var http = servidor.CreateClient();
        var correlacion = Substitute.For<ICorrelacionContexto>();
        correlacion.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        using var segunda = baseFabrica.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                Sustituir(servicios, movimientos, otp, calendarioAcademico);
                Reemplazar(servicios, programas);
                Reemplazar(servicios, planes);
                Reemplazar(servicios, ventanas);
                Reemplazar(servicios, siguientes);
                Reemplazar(servicios, presupuesto);
                Reemplazar(servicios, periodos);
                Reemplazar(servicios, politicaPausa);
                Reemplazar<IMovimientoPresupuestoPrograma>(servicios,
                    new MovimientosPresupuestoProgramaClient(http, correlacion, true));
                Reemplazar(servicios, reloj);
                servicios.RemoveAll<IAlmacenamientoArchivos>();
                servicios.AddSingleton<IAlmacenamientoArchivos, AlmacenHonesto>();
            }));
        using var becarioSegundo = Cliente(segunda, "BECARIO",
            postulanteId: inicio.EstudianteId);
        using var coordSegundo = Cliente(segunda, "COORDINADOR_PROGRAMA",
            programaId: inicio.ProgramaId, dosFactores: true);
        using var respuestaSolicitud = await PostAsync(becarioSegundo,
            $"/api/v1/becas/{oferta.BecaId}/renovaciones",
            new { periodoSolicitadoId = periodoNuevo, montoSolicitado = 1600m });
        await ExigirAsync(respuestaSolicitud, HttpStatusCode.Created);
        using var documentoSolicitud = System.Text.Json.JsonDocument.Parse(
            await respuestaSolicitud.Content.ReadAsStringAsync());
        var solicitudId = documentoSolicitud.RootElement.GetProperty("id").GetGuid();
        await ExigirAsync(await PostAsync(coordSegundo,
            $"/api/v1/renovaciones/{solicitudId}/evaluacion",
            new { aprobar = true, motivoDecision = "Cumple condiciones académicas" }),
            HttpStatusCode.OK);

        var pago = Assert.Single(baseFabrica.Outbox.Eventos.OfType<DesembolsoConfirmadoConOtpEvento>());
        var hecho = Assert.Single(baseFabrica.Outbox.Mensajes.OfType<EventoIntegracion<HechoReportable>>(),
            mensaje => mensaje.Payload.TipoHecho == "DESEMBOLSO_CONFIRMADO");
        Assert.Equal(pago.EventId, hecho.EventId);
        Assert.Equal(100m, hecho.Payload.Monto);
        Assert.Equal("USD", hecho.Payload.Moneda);
        Assert.Equal(inicio.UniversidadId, hecho.Payload.UniversidadAliadaId);
        Assert.Equal(inicio.CarreraId, hecho.Payload.CarreraId);
        var activacion = Assert.Single(baseFabrica.Outbox.Mensajes.OfType<EventoIntegracion<HechoReportable>>(),
            mensaje => mensaje.Payload.TipoHecho == "BECA_ACTIVADA" && mensaje.Payload.BecaId == oferta.BecaId);
        Assert.Equal(inicio.UniversidadId, activacion.Payload.UniversidadAliadaId);
        Assert.Equal(inicio.CarreraId, activacion.Payload.CarreraId);

        Guid sucesoraId;
        await using (var lectura = _fixture.CrearContexto())
        {
            var anterior = await lectura.Becas.SingleAsync(item => item.Id == oferta.BecaId);
            var sucesora = await lectura.Becas.SingleAsync(item => item.BecaAnteriorId == anterior.Id);
            Assert.Equal(EstadoBeca.Renovada, anterior.Estado);
            Assert.Equal(new DateOnly(2026, 12, 29), anterior.FechaOtorgamiento);
            Assert.Equal(new DateOnly(2026, 12, 30), anterior.FechaConclusionORevocacion);
            Assert.Equal(EstadoBeca.Activa, sucesora.Estado);
            Assert.Equal(anterior.CadenaBecaId, sucesora.CadenaBecaId);
            Assert.Equal(inicio.CarreraId, sucesora.CarreraId);
            Assert.Equal(inicio.UniversidadId, sucesora.UniversidadAliadaId);
            sucesoraId = sucesora.Id;
        }
        actualId = periodoNuevo;
        fechaOperacion = new DateTimeOffset(2027, 1, 16, 12, 0, 0,
            TimeSpan.Zero);
        using var formularioPrevio = FormularioSeguimiento(periodoNuevo, inicio.UniversidadId, notas);
        using var respuestaPrevia = await PostFormularioAsync(becarioSegundo,
            $"/api/v1/becas/{sucesoraId}/reportes-academicos", formularioPrevio);
        await ExigirAsync(respuestaPrevia, HttpStatusCode.Created);
        fechaOperacion = fechaOperacion.AddMinutes(1);
        using var formularioPausa = FormularioPdf(notas, "archivo", "soporte.pdf");
        formularioPausa.Add(new StringContent("PAUSA"), "tipoPausa");
        formularioPausa.Add(new StringContent("Licencia médica temporal"), "motivo");
        formularioPausa.Add(new StringContent("2027-01-16"), "fechaInicio");
        formularioPausa.Add(new StringContent("2027-02-16"), "fechaFinEstimada");
        formularioPausa.Add(new StringContent("1"), "duracionPeriodosSolicitada");
        formularioPausa.Add(new StringContent(Convert.ToHexString(SHA256.HashData(notas))), "hashSha256");
        using var pausa = await PostFormularioAsync(becarioSegundo,
            $"/api/v1/becas/{sucesoraId}/pausas", formularioPausa);
        await ExigirAsync(pausa, HttpStatusCode.Created);
        using var documentoPausa = System.Text.Json.JsonDocument.Parse(
            await pausa.Content.ReadAsStringAsync());
        var pausaId = documentoPausa.RootElement.GetProperty("pausaId").GetGuid();
        await VerificarReintentoAsync(servidor, coordSegundo, inicio.ProgramaId, sucesoraId,
            TipoMovimientoPresupuestoPrograma.Suspension, EstadoBeca.Activa,
            $"/api/v1/pausas/{pausaId}/evaluacion",
            new
            {
                aprobar = true,
                justificacionDictamen = "Pausa temporal aprobada",
                fechaRevisionObligatoria = "2027-01-31"
            });

        var apertura = Assert.Single(baseFabrica.Outbox.Eventos.OfType<PausaBecaAprobadaEvento>());
        var suspension = Assert.Single(baseFabrica.Outbox.Eventos.OfType<DesembolsosBecaSuspendidosEvento>(),
            evento => evento.SuspensionId == apertura.SuspensionId);
        Assert.Equal(pausaId, apertura.PausaId);
        Assert.Equal(new DateOnly(2027, 1, 31), apertura.FechaRevisionObligatoria);
        Assert.Equal(apertura.CorrelationId, suspension.CorrelationId);
        Assert.Null(suspension.FechaRevisionProgramada);
        Guid calendarioSucesora;
        await using (var consulta = _fixture.CrearContexto())
        {
            calendarioSucesora = (await consulta.CalendariosDesembolso.SingleAsync(c => c.BecaId == sucesoraId)).Id;
            Assert.Equal(EstadoBeca.Suspendida, (await consulta.Becas.SingleAsync(b => b.Id == sucesoraId)).Estado);
            Assert.Equal(EstadoDesembolso.Suspendido,
                (await consulta.Desembolsos.SingleAsync(d => d.CalendarioDesembolsoId == calendarioSucesora)).Estado);
        }

        fechaOperacion = fechaOperacion.AddDays(1);
        using var formularioReactivacion = FormularioSeguimiento(periodoNuevo, inicio.UniversidadId,
            "%PDF-1.7 constancia actualizada para retorno"u8.ToArray());
        using var respuestaReactivacion = await PostFormularioAsync(becarioSegundo,
            $"/api/v1/becas/{sucesoraId}/reportes-academicos", formularioReactivacion);
        await ExigirAsync(respuestaReactivacion, HttpStatusCode.Created);
        var reporteNuevo = await respuestaReactivacion.Content
            .ReadFromJsonAsync<ReporteAcademicoDto>();
        Assert.NotNull(reporteNuevo);
        using var formularioDuplicado = FormularioSeguimiento(periodoNuevo, inicio.UniversidadId,
            "%PDF-1.7 otro intento en la misma pausa"u8.ToArray());
        using var duplicado = await PostFormularioAsync(becarioSegundo,
            $"/api/v1/becas/{sucesoraId}/reportes-academicos", formularioDuplicado);
        await ExigirAsync(duplicado, HttpStatusCode.Conflict);
        await ExigirAsync(await PostAsync(coordSegundo,
            $"/api/v1/becas/{sucesoraId}/reportes-academicos/{reporteNuevo.Id}/evaluaciones"),
            HttpStatusCode.OK);
        await using (var escritura = _fixture.CrearContexto())
        {
            var autor = Substitute.For<IContextoOperacionActual>();
            autor.UsuarioId.Returns(Guid.CreateVersion7());
            autor.CorrelationId.Returns(Guid.CreateVersion7().ToString());
            var confirmacion = new ConfirmarEvaluacionPermanenciaHandler(
                new ReporteAcademicoRepository(escritura),
                new UnidadDeTrabajo(escritura), autor, reloj);
            await confirmacion.HandleAsync(new ConfirmarEvaluacionPermanenciaCommand(
                reporteNuevo.Id, true, "Cumple requisitos de reactivación",
                "Continuar la beca del nuevo periodo"));
        }
        fechaOperacion = fechaOperacion.AddHours(1);
        await VerificarReintentoAsync(servidor, coordSegundo, inicio.ProgramaId, sucesoraId,
            TipoMovimientoPresupuestoPrograma.Reanudacion, EstadoBeca.Suspendida,
            $"/api/v1/pausas/{pausaId}/reactivacion",
            new
            {
                reporteAcademicoId = reporteNuevo.Id,
                justificacion = "Reporte nuevo aprobado y evaluación favorable"
            });
        await using var final = _fixture.CrearContexto();
        Assert.Equal(EstadoPausa.Reactivada,
            (await final.PausasAplazamientos.SingleAsync(item => item.Id == pausaId)).Estado);
        var cierre = Assert.Single(baseFabrica.Outbox.Eventos.OfType<BecaReactivadaTrasPausaEvento>());
        Assert.Equal(apertura.PausaId, cierre.PausaId);
        Assert.Equal(apertura.SuspensionId, cierre.SuspensionId);
        Assert.Equal(reporteNuevo.Id, cierre.ReporteAcademicoId);
        Assert.Equal(2, await final.ReportesAcademicos.CountAsync(r => r.BecaId == sucesoraId));
        var ultimo = await new ReporteAcademicoRepository(final)
            .ObtenerPorBecaYPeriodoParaConsultaAsync(sucesoraId, periodoNuevo);
        Assert.Equal(reporteNuevo.Id, ultimo!.Id);
        Assert.Equal(EstadoDesembolso.Programado,
            (await final.Desembolsos.SingleAsync(d => d.CalendarioDesembolsoId == calendarioSucesora)).Estado);
        Assert.Equal(EstadoBeca.Activa,
            (await final.Becas.SingleAsync(item => item.Id == sucesoraId)).Estado);
        await movimientos.Received().RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(),
            Arg.Any<CancellationToken>());
    }

    private async Task VerificarReintentoAsync(WireMockServer servidor, HttpClient cliente,
        Guid programaId, Guid becaId, TipoMovimientoPresupuestoPrograma tipo,
        EstadoBeca estadoPrevio, string ruta, object datos)
    {
        var endpoint = $"/internal/v1/programas/{programaId}/movimientos-presupuesto";
        servidor.Reset();
        servidor.Given(Request.Create().WithPath(endpoint).UsingPost())
            .RespondWith(Response.Create().WithStatusCode(503));
        await ExigirAsync(await PostAsync(cliente, ruta, datos), HttpStatusCode.ServiceUnavailable);
        var intento = Assert.Single(servidor.LogEntries).RequestMessage!;
        await using var db = _fixture.CrearContexto();
        var almacen = new IntencionMovimientoFinancieroStore(db);
        var movimiento = Assert.Single(await almacen.ObtenerPorBecaAsync(becaId)).Movimiento;
        Assert.Equal(tipo, movimiento.Tipo);
        Assert.Equal(estadoPrevio, (await db.Becas.AsNoTracking().SingleAsync(b => b.Id == becaId)).Estado);
        Assert.Equal(movimiento.ClaveIdempotencia, intento.Headers!["Idempotency-Key"]!.Single());

        servidor.Reset();
        servidor.Given(Request.Create().WithPath(endpoint).UsingPost()
                .WithHeader("Idempotency-Key", movimiento.ClaveIdempotencia))
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                movimientoId = Guid.CreateVersion7(),
                referenciaId = movimiento.ReferenciaId,
                claveIdempotencia = movimiento.ClaveIdempotencia,
                estado = "REGISTRADO",
                huellaPayload = HuellaMovimientoPresupuesto.Calcular(movimiento)
            }));
        await ExigirAsync(await PostAsync(cliente, ruta, datos), HttpStatusCode.OK);
        Assert.Equal(intento.Body, Assert.Single(servidor.LogEntries).RequestMessage!.Body);
        Assert.Empty(await almacen.ObtenerPorBecaAsync(becaId));
    }

    private static void Sustituir(IServiceCollection servicios,
        IMovimientoPresupuestoPrograma movimientos, IOtpClient otp,
        ICalendarioAcademicoPrograma calendario)
    {
        Reemplazar(servicios, movimientos);
        Reemplazar(servicios, otp);
        Reemplazar(servicios, calendario);
        Reemplazar<ICifradorCuentaBancaria>(servicios,
            new CifradorCuentaBancariaAesGcm(
                Convert.ToBase64String(new byte[32])));
        servicios.RemoveAll<IContextoOperacionActual>();
        servicios.AddScoped<IContextoOperacionActual>(proveedor =>
            new ContextoConIp(proveedor.GetRequiredService<IHttpContextAccessor>()));
    }

    private static void Reemplazar<T>(IServiceCollection servicios, T instancia)
        where T : class
    {
        servicios.RemoveAll<T>();
        servicios.AddSingleton(instancia);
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

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente,
        string ruta, object? contenido = null, Guid? otpId = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta);
        solicitud.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
        if (otpId.HasValue)
            solicitud.Headers.Add("X-Autorizacion-OTP-Id", otpId.Value.ToString());
        if (contenido is not null)
            solicitud.Content = JsonContent.Create(contenido);
        return await cliente.SendAsync(solicitud);
    }

    private static async Task<HttpResponseMessage> PostFormularioAsync(HttpClient cliente,
        string ruta, MultipartFormDataContent formulario)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = formulario
        };
        solicitud.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
        return await cliente.SendAsync(solicitud);
    }

    private static MultipartFormDataContent FormularioSeguimiento(
        Guid periodoId, Guid universidadId, byte[] notas)
    {
        var formularioReactivacion = FormularioPdf(notas, "archivo", "notas-nuevas.pdf");
        formularioReactivacion.Add(new StringContent(periodoId.ToString()), "periodoAcademicoId");
        formularioReactivacion.Add(new StringContent("18"), "promedioPeriodo");
        formularioReactivacion.Add(new StringContent("5"), "materiasAprobadas");
        formularioReactivacion.Add(new StringContent("0"), "materiasReprobadas");
        formularioReactivacion.Add(new StringContent("0"), "materiasCursando");
        formularioReactivacion.Add(new StringContent("20"), "creditosAprobados");
        formularioReactivacion.Add(new StringContent("40"), "horasServicioCumplidas");
        formularioReactivacion.Add(new StringContent("https://archivos.prueba/servicio-nuevo.pdf"),
            "urlComprobanteServicio");
        formularioReactivacion.Add(new StringContent(new string('c', 64)),
            "hashComprobanteServicioSha256");
        formularioReactivacion.Add(new StringContent("MATRICULADO"), "estadoMatricula");
        formularioReactivacion.Add(new StringContent(universidadId.ToString()), "universidadAliadaId");
        formularioReactivacion.Add(new StringContent(Convert.ToHexString(SHA256.HashData(notas))),
            "hashSha256");
        return formularioReactivacion;
    }

    private static MultipartFormDataContent FormularioPdf(byte[] pdf,
        string campo, string nombre)
    {
        var formulario = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(pdf);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(archivo, campo, nombre);
        return formulario;
    }

    private static async Task ExigirAsync(HttpResponseMessage respuesta,
        HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == esperado,
            $"Se esperaba {(int)esperado} y se recibió {(int)respuesta.StatusCode}: {cuerpo}");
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
}
