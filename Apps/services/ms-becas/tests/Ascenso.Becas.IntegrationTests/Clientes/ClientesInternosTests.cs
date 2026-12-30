using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

public sealed class ClientesInternosTests
{
    private const string Correlacion = "correlacion-cliente-123";

    [Fact]
    public async Task Debe_ConsultarLaAdjudicabilidad_Cuando_MS_POSResponde200()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var estudianteId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/adjudicable")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    postulacionId,
                    convocatoriaOrigenId = convocatoriaId,
                    adjudicable = true,
                    programaBecaId = programaId,
                    estadoConfirmacionRanking = "CONFIRMADO",
                    clasificacion = "ADMITIDO",
                    posicionRanking = 1,
                    montoEstimadoBeca = 2000m,
                    promovidaDeListaEspera = false
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new PostulacionesClient(cliente, new CorrelacionFija())
            .ObtenerAdjudicabilidadAsync(postulacionId);

        resultado.Adjudicable.Should().BeTrue();
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.ProgramaBecaId.Should().Be(programaId);
        resultado.ConvocatoriaOrigenId.Should().Be(convocatoriaId);
        resultado.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        resultado.PosicionRanking.Should().Be(1);
        resultado.MontoEstimadoBeca.Should().Be(2000m);
        resultado.PeriodoCodigo.Should().BeEmpty();

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);
    }

    [Fact]
    public async Task Debe_MapearEl404_Cuando_LaPostulacionNoExisteEnMS_POS()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/adjudicable")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new PostulacionesClient(cliente, new CorrelacionFija())
            .ObtenerAdjudicabilidadAsync(postulacionId);

        var excepcion = await accion.Should().ThrowAsync<PostulacionNoEncontradaException>();
        excepcion.Which.Codigo.Should().Be("POSTULACION_NO_ENCONTRADA");
        excepcion.Which.EstadoHttp.Should().Be(422);
        excepcion.Which.PostulacionId.Should().Be(postulacionId);
    }

    [Fact]
    public async Task Debe_TratarComoNoAdjudicable_Cuando_MS_POSRespondeFalse()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/adjudicable")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    postulacionId,
                    adjudicable = false,
                    motivoNoAdjudicable = "sin cupo disponible"
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new PostulacionesClient(cliente, new CorrelacionFija())
            .ObtenerAdjudicabilidadAsync(postulacionId);

        resultado.Adjudicable.Should().BeFalse();
        resultado.MotivoNoAdjudicable.Should().Be("sin cupo disponible");
    }

    [Fact]
    public async Task Debe_PropagarElTimeout_Cuando_MS_POSNoRespondeATiempo()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/adjudicable")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithDelay(TimeSpan.FromSeconds(5))
                .WithBody("{}"));

        using var cliente = CrearCliente(
            servidor.Url,
            TimeSpan.FromMilliseconds(200));

        var accion = () => new PostulacionesClient(cliente, new CorrelacionFija())
            .ObtenerAdjudicabilidadAsync(postulacionId);

        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Debe_OtorgarLaPostulacion_ConIdempotenciaYCorrelacion()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/otorgar")
                .UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        await new PostulacionesClient(cliente, new CorrelacionFija())
            .OtorgarAsync(postulacionId, ofertaId);

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers!["Idempotency-Key"]!.Single().Should().Be($"otorgar-{ofertaId}");
        peticion.Headers[CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);
    }

    [Theory]
    [InlineData(409, "POSTULACION_NO_TRANSICIONABLE")]
    [InlineData(422, "POSTULACION_NO_OTORGABLE")]
    public async Task Debe_MapearElRechazoDeOtorgamiento_Cuando_MS_POSRespondeError(
        int estadoHttp,
        string codigoEsperado)
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/otorgar")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(estadoHttp)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{}"));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new PostulacionesClient(cliente, new CorrelacionFija())
            .OtorgarAsync(postulacionId, ofertaId);

        var excepcion = await accion.Should()
            .ThrowAsync<PostulacionOtorgamientoRechazadaException>();
        excepcion.Which.Codigo.Should().Be(codigoEsperado);
        excepcion.Which.EstadoHttp.Should().Be(estadoHttp);
    }

    [Fact]
    public async Task Debe_PropagarEl503_Cuando_MS_POSNoPuedeOtorgarLaPostulacion()
    {
        using var servidor = WireMockServer.Start();
        var postulacionId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{postulacionId}/otorgar")
                .UsingPost())
            .RespondWith(Response.Create().WithStatusCode(503));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new PostulacionesClient(cliente, new CorrelacionFija())
            .OtorgarAsync(postulacionId, ofertaId);

        var excepcion = await accion.Should().ThrowAsync<HttpRequestException>();
        excepcion.Which.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Debe_ReservarPresupuesto_Cuando_MS_PRGAceptaLaSolicitud()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var reservaId = Guid.CreateVersion7();
        var expiraEn = DateTimeOffset.UtcNow.AddMinutes(30);

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    reservaId,
                    estado = "PENDIENTE",
                    monto = 2000m,
                    cupos = 1,
                    expiraEn
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var solicitud = new SolicitudReservaPresupuesto(
            "OFERTA_BECA",
            ofertaId,
            periodoId,
            2000m,
            1);

        var resultado = await new ProgramasClient(cliente, new CorrelacionFija())
            .ReservarAsync(programaId, solicitud);

        resultado.ReservaId.Should().Be(reservaId);
        resultado.Estado.Should().Be("PENDIENTE");
        resultado.Monto.Should().Be(2000m);
        resultado.Cupos.Should().Be(1);
        resultado.ExpiraEn.Should().Be(expiraEn);

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers!["Idempotency-Key"]!.Single().Should().Be($"oferta-{ofertaId}");
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);

        using var cuerpo = JsonDocument.Parse(peticion.Body!);
        cuerpo.RootElement.GetProperty("referenciaTipo").GetString()
            .Should().Be("OFERTA_BECA");
        cuerpo.RootElement.GetProperty("referenciaId").GetGuid().Should().Be(ofertaId);
        cuerpo.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
        cuerpo.RootElement.GetProperty("monto").GetDecimal().Should().Be(2000m);
        cuerpo.RootElement.GetProperty("cupos").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Debe_ReutilizarLaMismaClaveDeIdempotencia_Cuando_SeRepiteLaReserva()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    reservaId = Guid.CreateVersion7(),
                    estado = "PENDIENTE",
                    monto = 1000m,
                    cupos = 1,
                    expiraEn = DateTimeOffset.UtcNow.AddMinutes(30)
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var clienteProgramas = new ProgramasClient(cliente, new CorrelacionFija());
        var solicitud = new SolicitudReservaPresupuesto(
            "OFERTA_BECA",
            ofertaId,
            Guid.CreateVersion7(),
            1000m,
            1);

        await clienteProgramas.ReservarAsync(programaId, solicitud);
        await clienteProgramas.ReservarAsync(programaId, solicitud);

        var claves = servidor.LogEntries
            .Select(entrada => entrada.RequestMessage!.Headers!["Idempotency-Key"]!.Single())
            .ToList();

        claves.Should().HaveCount(2);
        claves.Should().OnlyContain(clave => clave == $"oferta-{ofertaId}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Debe_ReservarRenovacionConReferenciaYClaveEstable(bool acuseValido)
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var reservaId = Guid.CreateVersion7();
        var becaAnteriorId = Guid.CreateVersion7();
        var reservaAnteriorId = Guid.CreateVersion7();
        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    reservaId,
                    estado = "PENDIENTE",
                    monto = 1600m,
                    cupos = 0,
                    becaAnteriorId,
                    reservaAnteriorId,
                    saldoAnterior = acuseValido ? 500m : 499m,
                    expiraEn = DateTimeOffset.UtcNow.AddMinutes(5)
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var programas = new ProgramasClient(cliente, new CorrelacionFija());
        var solicitud = new SolicitudReservaPresupuesto(
            "RENOVACION", solicitudId, periodoId, 1600m, 0, becaAnteriorId, reservaAnteriorId, 500m);

        if (!acuseValido)
        {
            await Assert.ThrowsAsync<HttpRequestException>(() =>
                programas.ReservarAsync(programaId, solicitud));
            return;
        }

        var resultado = await programas.ReservarAsync(programaId, solicitud);

        resultado.ReservaId.Should().Be(reservaId);
        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers!["Idempotency-Key"]!.Single()
            .Should().Be($"renovacion-{solicitudId}");
        using var cuerpo = JsonDocument.Parse(peticion.Body!);
        cuerpo.RootElement.GetProperty("cupos").GetInt32().Should().Be(0);
        cuerpo.RootElement.GetProperty("becaAnteriorId").GetGuid().Should().Be(becaAnteriorId);
        cuerpo.RootElement.GetProperty("reservaAnteriorId").GetGuid().Should().Be(reservaAnteriorId);
        cuerpo.RootElement.GetProperty("saldoAnterior").GetDecimal().Should().Be(500m);
        cuerpo.RootElement.GetProperty("referenciaTipo").GetString()
            .Should().Be("RENOVACION");
        cuerpo.RootElement.GetProperty("referenciaId").GetGuid()
            .Should().Be(solicitudId);
        cuerpo.RootElement.GetProperty("periodoAcademicoId").GetGuid()
            .Should().Be(periodoId);
    }

    [Fact]
    public async Task Debe_MapearEl409_Cuando_MS_PRGSinCupoOPresupuesto()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(409)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {"code":"SIN_CUPO_O_PRESUPUESTO","message":"sin cupo"}
                    """));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ReservarAsync(
                programaId,
                new SolicitudReservaPresupuesto(
                    "OFERTA_BECA",
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    1000m,
                    1));

        var excepcion = await accion.Should()
            .ThrowAsync<ReservaPresupuestoRechazadaException>();
        excepcion.Which.Codigo.Should().Be(
            ReservaPresupuestoRechazadaException.CodigoSinCupoOPresupuesto);
        excepcion.Which.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public async Task Debe_MapearEl422_Cuando_MS_PRGConvenioVencido()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(422)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {"codigo":"CONVENIO_VENCIDO","mensaje":"convenio vencido"}
                    """));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ReservarAsync(
                programaId,
                new SolicitudReservaPresupuesto(
                    "OFERTA_BECA",
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    1000m,
                    1));

        var excepcion = await accion.Should()
            .ThrowAsync<ReservaPresupuestoRechazadaException>();
        excepcion.Which.Codigo.Should().Be(
            ReservaPresupuestoRechazadaException.CodigoConvenioVencido);
        excepcion.Which.EstadoHttp.Should().Be(422);
    }

    [Fact]
    public async Task Debe_ObtenerCondicionesVigentes_Cuando_MS_PRGEncuentraLaConfiguracion()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var costoId = Guid.CreateVersion7();
        var convenioId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/condiciones")
                .WithParam("carreraId", carreraId.ToString())
                .WithParam("periodoId", periodoId.ToString())
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = programaId,
                    codigo = "PROG-BECAS",
                    nombre = "Programa de becas de prueba",
                    duracionPeriodos = 4,
                    permiteAcumulacion = false,
                    requiereCompromisoFirmado = true,
                    estado = "ACTIVO",
                    carreraId,
                    periodoAcademicoId = periodoId,
                    universidadAliadaId = universidadId,
                    politicaCobertura = new
                    {
                        modalidad = "MONTO_FIJO",
                        porcentajeCobertura = 0m,
                        montoFijoPeriodo = 750m,
                        moneda = "USD"
                    },
                    condicionesPermanencia = new
                    {
                        promedioMinimoRenovacion = 14m,
                        materiasMinimasAprobadas = 4,
                        maximoMateriasReprobadas = 1,
                        horasServicioPorPeriodo = 80,
                        consecuenciaIncumplimiento = "SUSPENSION"
                    },
                    costoMatricula = new
                    {
                        costoMatriculaReferenciaId = costoId,
                        carreraId,
                        periodoAcademicoId = periodoId,
                        montoReferenciaMatricula = 1500m,
                        moneda = "USD",
                        numeroVersion = 2,
                        fechaVigenciaDesde = new DateOnly(2026, 1, 1),
                        fechaVigenciaHasta = (DateOnly?)null,
                        estado = "VIGENTE"
                    },
                    convenio = new
                    {
                        universidadAliadaId = universidadId,
                        convenioId,
                        estado = "VIGENTE",
                        fechaFin = new DateOnly(2027, 12, 31)
                    }
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new ProgramasClient(cliente, new CorrelacionFija())
            .ObtenerCondicionesAsync(programaId, carreraId, periodoId, universidadId);

        resultado.Should().NotBeNull();
        resultado!.PoliticaCobertura.Modalidad.Should().Be(TipoCobertura.MontoFijo);
        resultado.PoliticaCobertura.MontoFijoPeriodo.Should().Be(750m);
        resultado.CondicionesPermanencia.ConsecuenciaIncumplimiento
            .Should().Be(ConsecuenciaPermanencia.Suspension);
        resultado.CostoMatricula.CostoMatriculaReferenciaId.Should().Be(costoId);
        resultado.CostoMatricula.MontoReferenciaMatricula.Should().Be(1500m);
        resultado.Convenio.ConvenioId.Should().Be(convenioId);
        resultado.Nombre.Should().Be("Programa de becas de prueba");
        resultado.DuracionPeriodos.Should().Be(4);
        resultado.RequiereCompromisoFirmado.Should().BeTrue();

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);
    }

    [Fact]
    public async Task Debe_DevolverCondicionesNulas_Cuando_MS_PRGNoEncuentraLaConfiguracion()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/condiciones")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new ProgramasClient(cliente, new CorrelacionFija())
            .ObtenerCondicionesAsync(
                programaId,
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7());

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task Debe_ResponderConfiguracionNoDisponible_Cuando_MS_PRGDevuelveCondicionesIncompletas()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/condiciones")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"politicaCobertura":null,"condicionesPermanencia":null}"""));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ObtenerCondicionesAsync(
                programaId,
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7());

        var excepcion = await accion.Should()
            .ThrowAsync<ConfiguracionProgramaNoDisponibleException>();
        excepcion.Which.Codigo.Should().Be(
            ConfiguracionProgramaNoDisponibleException.CodigoError);
        excepcion.Which.EstadoHttp.Should().Be(422);
    }

    [Fact]
    public async Task Debe_Responder422_Cuando_ElArancelDevueltoNoEsValido()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/condiciones")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = programaId,
                    codigo = "PROG-BECAS",
                    nombre = "Programa de becas de prueba",
                    duracionPeriodos = 4,
                    permiteAcumulacion = false,
                    requiereCompromisoFirmado = false,
                    estado = "ACTIVO",
                    carreraId,
                    periodoAcademicoId = periodoId,
                    universidadAliadaId = universidadId,
                    politicaCobertura = new { modalidad = "TOTAL" },
                    condicionesPermanencia = new { consecuenciaIncumplimiento = "SUSPENSION" },
                    costoMatricula = new
                    {
                        costoMatriculaReferenciaId = Guid.CreateVersion7(),
                        carreraId,
                        periodoAcademicoId = periodoId,
                        montoReferenciaMatricula = 0m,
                        moneda = "USD",
                        numeroVersion = 1,
                        fechaVigenciaDesde = new DateOnly(2026, 1, 1),
                        estado = "VIGENTE"
                    },
                    convenio = new
                    {
                        universidadAliadaId = universidadId,
                        convenioId = Guid.CreateVersion7(),
                        fechaFin = new DateOnly(2027, 12, 31),
                        estado = "VIGENTE"
                    }
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ObtenerCondicionesAsync(programaId, carreraId, periodoId, universidadId);

        var excepcion = await accion.Should()
            .ThrowAsync<ConfiguracionProgramaNoDisponibleException>();
        excepcion.Which.EstadoHttp.Should().Be(422);
    }

    [Fact]
    public async Task Debe_MapearConvenioVencido_Cuando_MS_PRGRechazaLasCondiciones()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/condiciones")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(422)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"codigo":"CONVENIO_VENCIDO"}"""));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ObtenerCondicionesAsync(
                programaId,
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7());

        var excepcion = await accion.Should()
            .ThrowAsync<ReservaPresupuestoRechazadaException>();
        excepcion.Which.Codigo.Should().Be(
            ReservaPresupuestoRechazadaException.CodigoConvenioVencido);
    }

    [Theory]
    [InlineData("confirmar")]
    [InlineData("activar")]
    [InlineData("liberar")]
    public async Task Debe_CambiarEstadoDeReserva_ConClaveEstable(
        string operacion)
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var reservaId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas/{reservaId}/{operacion}")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    reservaId,
                    estado = operacion switch
                    {
                        "confirmar" => "CONFIRMADA",
                        "activar" => "ACTIVADA",
                        _ => "LIBERADA"
                    },
                    monto = 1000m,
                    cupos = 1,
                    expiraEn = DateTimeOffset.UtcNow.AddMinutes(30)
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var programas = new ProgramasClient(cliente, new CorrelacionFija());

        for (var intento = 0; intento < 2; intento++)
        {
            switch (operacion)
            {
                case "confirmar":
                    await programas.ConfirmarReservaAsync(programaId, reservaId, ofertaId);
                    break;
                case "activar":
                    await programas.ActivarReservaAsync(programaId, reservaId, ofertaId);
                    break;
                default:
                    await programas.LiberarReservaAsync(programaId, reservaId, ofertaId);
                    break;
            }
        }

        servidor.LogEntries.Should().HaveCount(2);
        foreach (var entrada in servidor.LogEntries)
        {
            entrada.RequestMessage!.Headers![ProgramasClient.EncabezadoIdempotencia]!
                .Single().Should().Be($"{operacion}-{ofertaId}");
            entrada.RequestMessage.Headers[CorrelacionConstantes.Encabezado]!
                .Single().Should().Be(Correlacion);
        }
    }

    [Fact]
    public async Task Debe_RechazarAcuseDeReservaInconsistente()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var reservaId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas/{reservaId}/activar")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    reservaId = Guid.CreateVersion7(),
                    estado = "CONFIRMADA",
                    monto = 1000m,
                    cupos = 1,
                    expiraEn = DateTimeOffset.UtcNow.AddMinutes(30)
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new ProgramasClient(cliente, new CorrelacionFija())
            .ActivarReservaAsync(programaId, reservaId, ofertaId);

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Debe_ObtenerElPeriodoActual_Cuando_MS_PLTRespondeConUnPeriodoVigente()
    {
        using var servidor = WireMockServer.Start();
        var periodoId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/periodos-academicos/actual")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    id = periodoId,
                    periodoAcademicoId = periodoId,
                    codigo = "2026-2",
                    nombre = "Segundo periodo 2026",
                    ordenSecuencia = 2,
                    fechaInicio = new DateOnly(2026, 7, 1),
                    fechaFin = new DateOnly(2026, 12, 31),
                    estado = "VIGENTE",
                    esActual = true
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new PeriodosAcademicosClient(cliente, new CorrelacionFija())
            .ObtenerActualAsync();

        resultado.PeriodoAcademicoId.Should().Be(periodoId);
        resultado.Codigo.Should().Be("2026-2");
        resultado.Estado.Should().Be("VIGENTE");
        resultado.EsActual.Should().BeTrue();

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);
    }

    [Theory]
    [InlineData("PROGRAMADO")]
    [InlineData("FINALIZADO")]
    public async Task Debe_FallarCerrado_Cuando_MS_PLTRespondeConPeriodoNoVigente(string estadoNoVigente)
    {
        using var servidor = WireMockServer.Start();
        var periodoId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/periodos-academicos/actual")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    id = periodoId,
                    periodoAcademicoId = periodoId,
                    codigo = "2026-1",
                    nombre = "Primer periodo 2026",
                    ordenSecuencia = 1,
                    fechaInicio = new DateOnly(2026, 1, 15),
                    fechaFin = new DateOnly(2026, 7, 15),
                    estado = estadoNoVigente,
                    esActual = true
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new PeriodosAcademicosClient(cliente, new CorrelacionFija())
            .ObtenerActualAsync();

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Debe_ObtenerElPeriodoActual_Cuando_MS_PLTRespondeConUnPeriodoActivo()
    {
        using var servidor = WireMockServer.Start();
        var periodoId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/periodos-academicos/actual")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    periodoAcademicoId = periodoId,
                    codigo = "2026-2",
                    nombre = "Segundo periodo 2026",
                    ordenSecuencia = 2,
                    fechaInicio = new DateOnly(2026, 7, 1),
                    fechaFin = new DateOnly(2026, 12, 31),
                    estado = "ACTIVO",
                    esActual = true
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new PeriodosAcademicosClient(cliente, new CorrelacionFija())
            .ObtenerActualAsync();

        resultado.PeriodoAcademicoId.Should().Be(periodoId);
        resultado.Codigo.Should().Be("2026-2");
        resultado.EsActual.Should().BeTrue();

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single().Should().Be(Correlacion);
    }

    [Fact]
    public async Task Debe_FallarCerrado_Cuando_MS_PLTResponde503AlConsultarPeriodoActual()
    {
        using var servidor = WireMockServer.Start();

        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/periodos-academicos/actual")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new PeriodosAcademicosClient(cliente, new CorrelacionFija())
            .ObtenerActualAsync();

        var excepcion = await accion.Should().ThrowAsync<HttpRequestException>();
        excepcion.Which.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Theory]
    [InlineData(TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", "CONFIRMAR_DESEMBOLSO")]
    [InlineData(TipoOperacionOTP.ModificarDatosPago, "BECA", "MODIFICAR_DATOS_PAGO")]
    [InlineData(TipoOperacionOTP.RevocarBeca, "BECA", "REVOCAR_BECA")]
    public async Task Debe_ConsumirElOtp_Cuando_MS_PLTConfirmaElConsumo(
        TipoOperacionOTP operacion, string recursoTipo, string codigoOperacion)
    {
        using var servidor = WireMockServer.Start();
        var autorizacionOtpId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var recursoId = Guid.CreateVersion7();

        var huellaVinculacion = CalculadorHuellaVinculacionOtp.Calcular(
            autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId,
            "huella-payload");
        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/otp/consumir")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    consumido = true,
                    reciboConsumoId = Guid.CreateVersion7(),
                    autorizacionOtpId,
                    claveIdempotencia = $"otp-{autorizacionOtpId:N}",
                    huellaVinculacion,
                    fechaConsumoUtc = DateTimeOffset.UtcNow
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new OtpClient(cliente, new CorrelacionFija())
            .ConsumirAsync(
                autorizacionOtpId,
                usuarioId,
                operacion,
                recursoTipo,
                recursoId,
                "huella-payload",
                "123456");

        resultado.Consumido.Should().BeTrue();
        resultado.CodigoError.Should().BeNull();

        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Headers!["Idempotency-Key"]!.Single().Should()
            .Be($"otp-{autorizacionOtpId:N}");

        using var cuerpo = JsonDocument.Parse(peticion.Body!);
        cuerpo.RootElement.GetProperty("autorizacionOtpId").GetGuid().Should().Be(autorizacionOtpId);
        cuerpo.RootElement.GetProperty("usuarioId").GetGuid().Should().Be(usuarioId);
        cuerpo.RootElement.GetProperty("operacion").GetString()
            .Should().Be(codigoOperacion);
        cuerpo.RootElement.GetProperty("recursoTipo").GetString()
            .Should().Be(recursoTipo);
        cuerpo.RootElement.GetProperty("recursoId").GetGuid().Should().Be(recursoId);
        cuerpo.RootElement.GetProperty("huellaPayload").GetString()
            .Should().Be("huella-payload");
        cuerpo.RootElement.GetProperty("codigo").GetString().Should().Be("123456");
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{")]
    [InlineData(200, "null")]
    [InlineData(200, "{}")]
    [InlineData(200, """{"consumido":false,"codigoError":"OTP_INVALIDO"}""")]
    [InlineData(201, "{\"consumido\":true}")]
    public async Task Debe_FallarCerrado_Cuando_MS_PLTNoConfirmaElConsumoOtp(
        int estado, string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath("/internal/v1/otp/consumir").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(estado)
                .WithHeader("Content-Type", "application/json")
                .WithBody(cuerpo));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new OtpClient(cliente, new CorrelacionFija())
            .ConsumirAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(),
                "huella-payload", "123456");

        var excepcion = await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        excepcion.Which.Codigo.Should().Be("DEPENDENCIA_NO_DISPONIBLE");
        excepcion.Which.Dependencia.Should().Be("MS-PLT");
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(500)]
    [InlineData(200)]
    public async Task ConsultaOtpInvalidaNoReenviaElCodigo(int estado)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody("{"));
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new OtpClient(cliente, new CorrelacionFija())
            .ConsultarConsumoAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(),
                "huella-payload");

        var error = await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        error.Which.EstadoHttp.Should().Be(503);
        error.Which.Codigo.Should().Be("DEPENDENCIA_NO_DISPONIBLE");
        servidor.LogEntries.Should().ContainSingle();
        servidor.LogEntries.Single().RequestMessage!.Method.Should().Be("GET");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TimeoutOtpSeTraduceEnDependenciaNoDisponible(bool consultar)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().WithPath("/internal/v1/otp/*"))
            .RespondWith(Response.Create().WithDelay(TimeSpan.FromSeconds(2)).WithStatusCode(200));
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromMilliseconds(250));
        var otp = new OtpClient(cliente, new CorrelacionFija());
        Func<Task> accion = () => consultar
            ? otp.ConsultarConsumoAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(), "huella")
            : otp.ConsumirAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(), "huella", "123456");

        var error = await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        error.Which.EstadoHttp.Should().Be(503);
        error.Which.InnerException.Should().BeNull();
    }

    [Fact]
    public async Task Debe_FallarCerrado_SiLaConciliacionOtpNoEstaConfirmada()
    {
        using var servidor = WireMockServer.Start();
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var otp = new OtpClient(cliente, new CorrelacionFija(), conciliacionHabilitada: false);

        var accion = () => otp.ConsultarConsumoAsync(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoOperacionOTP.ConfirmarDesembolso,
            "DESEMBOLSO",
            Guid.CreateVersion7(),
            "huella-payload");

        var excepcion = await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        excepcion.Which.Codigo.Should().Be("DEPENDENCIA_NO_DISPONIBLE");
        excepcion.Which.Dependencia.Should().Be("MS-PLT");
        servidor.LogEntries.Should().BeEmpty();
    }

    [Theory]
    [InlineData("CONSUMIDO", EstadoConciliacionOtp.Consumido)]
    [InlineData("PENDIENTE", EstadoConciliacionOtp.Pendiente)]
    [InlineData("EXPIRADO", EstadoConciliacionOtp.Expirado)]
    [InlineData("BLOQUEADO", EstadoConciliacionOtp.Bloqueado)]
    public async Task Debe_ConciliarEstadoOtp_ConReciboSoloParaConsumido(
        string estado, EstadoConciliacionOtp esperado)
    {
        using var servidor = WireMockServer.Start();
        var autorizacion = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var recurso = Guid.CreateVersion7();
        var clave = $"otp-{autorizacion:N}";
        var consumido = esperado == EstadoConciliacionOtp.Consumido;
        Guid? reciboConsumoId = consumido ? Guid.CreateVersion7() : null;
        DateTimeOffset? fechaConsumoUtc = consumido ? DateTimeOffset.UtcNow : null;
        var huella = CalculadorHuellaVinculacionOtp.Calcular(
            autorizacion, usuario, TipoOperacionOTP.ConfirmarDesembolso,
            "DESEMBOLSO", recurso, "huella-payload");
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/otp/consumos/{clave}").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    estado,
                    reciboConsumoId,
                    fechaConsumoUtc,
                    autorizacionOtpId = autorizacion,
                    claveIdempotencia = clave,
                    huellaVinculacion = huella
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new OtpClient(cliente, new CorrelacionFija())
            .ConsultarConsumoAsync(autorizacion, usuario,
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", recurso,
                "huella-payload");

        resultado.Estado.Should().Be(esperado);
        resultado.ConsumoConfirmado.Should().Be(consumido);
        resultado.Recibo.Should().Be(consumido
            ? new ReciboConsumoOtp(reciboConsumoId!.Value, autorizacion, clave, huella, fechaConsumoUtc!.Value)
            : null);
        servidor.LogEntries.Should().ContainSingle();
        servidor.LogEntries.Single().RequestMessage!.Method.Should().Be("GET");
    }

    [Fact]
    public async Task Debe_FallarCerrado_CuandoElReciboConciliadoNoCoincide()
    {
        using var servidor = WireMockServer.Start();
        var autorizacion = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var recurso = Guid.CreateVersion7();
        var clave = $"otp-{autorizacion:N}";
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    estado = "CONSUMIDO",
                    reciboConsumoId = Guid.CreateVersion7(),
                    autorizacionOtpId = autorizacion,
                    claveIdempotencia = clave,
                    huellaVinculacion = "huella-distinta",
                    fechaConsumoUtc = DateTimeOffset.UtcNow
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new OtpClient(cliente, new CorrelacionFija())
            .ConsultarConsumoAsync(autorizacion, usuario,
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", recurso,
                "huella-payload");

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Debe_FallarCerrado_CuandoMSPLTRechazaLaAutenticacionS2S(int estado)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().WithPath("/internal/v1/otp/consumir").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(estado));
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));

        var accion = () => new OtpClient(cliente, new CorrelacionFija())
            .ConsumirAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(),
                "huella-payload", "123456");

        var excepcion = await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        excepcion.Which.Codigo.Should().Be("DEPENDENCIA_NO_DISPONIBLE");
    }

    [Theory]
    [InlineData(403, "OTP_BLOQUEADO", TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO")]
    [InlineData(410, "OTP_EXPIRADO", TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO")]
    [InlineData(403, "OTP_BLOQUEADO", TipoOperacionOTP.ModificarDatosPago, "BECA")]
    [InlineData(410, "OTP_EXPIRADO", TipoOperacionOTP.ModificarDatosPago, "BECA")]
    [InlineData(422, "OTP_INVALIDO", TipoOperacionOTP.ModificarDatosPago, "BECA")]
    public async Task Debe_DevolverElCodigoDeError_Cuando_MS_PLTRechazaElOtp(
        int estado,
        string codigo, TipoOperacionOTP operacion, string recursoTipo)
    {
        using var servidor = WireMockServer.Start();

        servidor
            .Given(Request.Create()
                .WithPath("/internal/v1/otp/consumir")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(estado)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { code = codigo })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var resultado = await new OtpClient(cliente, new CorrelacionFija())
            .ConsumirAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                operacion,
                recursoTipo,
                Guid.CreateVersion7(),
                "huella-payload",
                "123456");

        resultado.Consumido.Should().BeFalse();
        resultado.CodigoError.Should().Be(codigo);
    }

    [Theory]
    [InlineData("OTP_YA_CONSUMIDO")]
    [InlineData("OTP_IDEMPOTENCIA_CONFLICTO")]
    public async Task ConflictoOtpNoEsUnRechazoQueDescarteLaIntencion(string codigo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().WithPath("/internal/v1/otp/consumir").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(409)
                .WithBody(JsonSerializer.Serialize(new { code = codigo })));
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var accion = () => new OtpClient(cliente, new CorrelacionFija())
            .ConsumirAsync(Guid.CreateVersion7(), Guid.CreateVersion7(),
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", Guid.CreateVersion7(),
                "huella-payload", "123456");

        var error = await accion.Should().ThrowAsync<ConflictoOperacionException>();
        error.Which.EstadoHttp.Should().Be(409);
        servidor.LogEntries.Should().ContainSingle();
    }

    [Fact]
    public async Task Debe_UsarClavesDistintas_ParaAutorizacionesDeLaMismaBeca()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath("/internal/v1/otp/consumir").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(422)
                .WithHeader("Content-Type", "application/problem+json")
                .WithBody("""{"code":"OTP_INVALIDO"}"""));
        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var otp = new OtpClient(cliente, new CorrelacionFija());
        var usuarioId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var primera = Guid.CreateVersion7();
        var segunda = Guid.CreateVersion7();

        await otp.ConsumirAsync(primera, usuarioId, TipoOperacionOTP.ModificarDatosPago,
            "BECA", becaId, "huella-primera", "123456");
        await otp.ConsumirAsync(segunda, usuarioId, TipoOperacionOTP.ModificarDatosPago,
            "BECA", becaId, "huella-segunda", "654321");

        var claves = servidor.LogEntries.Select(item =>
            item.RequestMessage!.Headers!["Idempotency-Key"]!.Single()).ToArray();
        claves.Should().BeEquivalentTo($"otp-{primera:N}", $"otp-{segunda:N}");
    }

    [Fact]
    public async Task Debe_Traducir409TransicionEstadoReservaInvalida_Cuando_ConfirmaReservaExpirada()
    {
        using var servidor = WireMockServer.Start();
        var programaId = Guid.CreateVersion7();
        var reservaId = Guid.CreateVersion7();
        var ofertaId = Guid.CreateVersion7();

        servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{programaId}/reservas/{reservaId}/confirmar")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(409)
                .WithHeader("Content-Type", "application/problem+json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA",
                    detail = "La reserva expiró antes de confirmarse."
                })));

        using var cliente = CrearCliente(servidor.Url, TimeSpan.FromSeconds(3));
        var programas = new ProgramasClient(cliente, new CorrelacionFija());

        var accion = () => programas.ConfirmarReservaAsync(programaId, reservaId, ofertaId);

        var excepcion = await accion.Should().ThrowAsync<ReservaPresupuestoRechazadaException>();
        excepcion.Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");
        excepcion.Which.EstadoHttp.Should().Be(409);
    }

    private static HttpClient CrearCliente(string? url, TimeSpan timeout)
        => new()
        {
            BaseAddress = new Uri(url ?? throw new InvalidOperationException("WireMock no inició.")),
            Timeout = timeout
        };

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => Correlacion;
    }
}
