using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

public sealed class CalendarioYPlanProgramaClientTests
{
    private readonly Guid _programaId = Guid.CreateVersion7();
    private readonly Guid _periodoId = Guid.CreateVersion7();

    [Theory]
    [InlineData("asignado", true)]
    [InlineData("sin-asignar", true)]
    [InlineData("otro-enlace", false)]
    [InlineData("sin-convenio", false)]
    [InlineData("inactiva", false)]
    [InlineData("sin-vinculo", false)]
    [InlineData("programa-cerrado", false)]
    [InlineData("otro-programa", false)]
    [InlineData("otra-universidad", false)]
    [InlineData("no-encontrada", false)]
    [InlineData("deshabilitado", false)]
    public async Task VerificaVinculoDeProgramaConUniversidadYEnlace(string caso, bool autorizado)
    {
        var universidad = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        using var servidor = WireMockServer.Start();
        var ruta = $"/internal/v1/programas/{_programaId}/universidades/{universidad}/vinculo";
        servidor.Given(Request.Create().WithPath(ruta).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(caso == "no-encontrada" ? 404 : 200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = caso == "otro-programa" ? Guid.CreateVersion7() : _programaId,
                    universidadAliadaId = caso == "otra-universidad" ? Guid.CreateVersion7() : universidad,
                    programaEstado = caso == "programa-cerrado" ? "CERRADO" : "ACTIVO",
                    universidadActiva = caso != "inactiva",
                    tieneConvenioVigente = caso != "sin-convenio",
                    vinculadaAlPrograma = caso != "sin-vinculo",
                    usuarioEnlaceId = caso switch
                    {
                        "otro-enlace" => Guid.CreateVersion7(),
                        "sin-asignar" => (Guid?)null,
                        _ => usuario
                    }
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new VinculoProgramaUniversidadClient(http, new CorrelacionFija(), caso != "deshabilitado");
        Assert.Equal(autorizado, await cliente.VerificarAsync(_programaId, universidad, usuario));
        if (caso == "deshabilitado")
            Assert.Empty(servidor.LogEntries);
        else
            Assert.Equal("correlacion-contrato", Assert.Single(Assert.Single(servidor.LogEntries)
                .RequestMessage!.Headers![CorrelacionConstantes.Encabezado]!));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(503)]
    public async Task VinculoSinCampoDeEnlaceOConErrorTecnicoNoAutoriza(int estado)
    {
        var universidad = Guid.CreateVersion7();
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(JsonSerializer.Serialize(new
            {
                programaBecaId = _programaId,
                universidadAliadaId = universidad,
                programaEstado = "ACTIVO",
                universidadActiva = true,
                tieneConvenioVigente = true,
                vinculadaAlPrograma = true
            })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new VinculoProgramaUniversidadClient(http, new CorrelacionFija(), true);
        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            cliente.VerificarAsync(_programaId, universidad, Guid.CreateVersion7()));
    }

    [Fact]
    public async Task CalendarioLeeFechaOficialYPropagaCorrelacion()
    {
        using var servidor = WireMockServer.Start();
        var ruta = $"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/calendario-academico";
        servidor.Given(Request.Create().WithPath(ruta).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoId,
                    fechaLimiteReporteAcademico = "2027-06-30",
                    activo = true
                })));

        using var http = CrearHttp(servidor.Url);
        var cliente = new CalendarioAcademicoProgramaClient(http, new CorrelacionFija());

        (await cliente.ObtenerFechaLimiteReporteAsync(_programaId, _periodoId))
            .Should().Be(new DateOnly(2027, 6, 30));
        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Path.Should().Be(ruta);
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single()
            .Should().Be("correlacion-contrato");
    }

    [Fact]
    public async Task CalendarioIdentificadoSinFechaNoInventaUnaFechaLimite()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody(JsonSerializer.Serialize(new
            {
                programaBecaId = _programaId,
                periodoAcademicoId = _periodoId,
                activo = true
            })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new CalendarioAcademicoProgramaClient(http, new CorrelacionFija());
        Assert.Null(await cliente.ObtenerFechaLimiteReporteAsync(_programaId, _periodoId));
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "no-json")]
    [InlineData(503, "")]
    public async Task CalendarioFallaCerradoSinFechaVerificable(int estado, string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(cuerpo));
        using var http = CrearHttp(servidor.Url);
        var cliente = new CalendarioAcademicoProgramaClient(http, new CorrelacionFija());

        var accion = () => cliente.ObtenerFechaLimiteReporteAsync(_programaId, _periodoId);
        (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Dependencia.Should().Be("MS-PRG: calendario académico");
        servidor.LogEntries.Should().ContainSingle().Subject.ResponseMessage!.StatusCode.Should().Be(estado);
    }

    [Fact]
    public async Task PlanLeeCuotasOficialesSinInferirDatos()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(PlanJson(_programaId, _periodoId)));
        ConfigurarPeriodo(servidor, _periodoId, "2027-01-01", "2027-06-30");
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http,
            new CorrelacionFija());

        var plan = await cliente.ObtenerAsync(_programaId, _periodoId);

        plan.Should().NotBeNull();
        plan!.Cuotas.Should().HaveCount(2);
        plan.Cuotas.Sum(cuota => cuota.Monto).Should().Be(80m);
        servidor.LogEntries.Should().ContainSingle(entrada =>
                entrada.RequestMessage!.Path ==
                $"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
            .Subject.RequestMessage!.Path
            .Should().Be($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos");
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("no-json")]
    public async Task PlanFallaCerradoSinCamposObligatorios(string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody(cuerpo));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task PlanRechazaIdentidadDeOtroPeriodo()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(PlanJson(_programaId, Guid.CreateVersion7())));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task PlanRechazaCuotasFueraDelPeriodoInstitucional()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(PlanJson(_programaId, _periodoId)));
        ConfigurarPeriodo(servidor, _periodoId, "2027-02-01", "2027-05-31");
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData("id", true)]
    [InlineData("id", false)]
    [InlineData("periodoAcademicoId", true)]
    [InlineData("periodoAcademicoId", false)]
    public async Task PlanRechazaIdentificadorInstitucionalAusenteOContradictorio(
        string campo, bool ausente)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(PlanJson(_programaId, _periodoId)));
        var periodo = new Dictionary<string, object>
        {
            ["id"] = _periodoId,
            ["periodoAcademicoId"] = _periodoId,
            ["fechaInicio"] = "2027-01-01",
            ["fechaFin"] = "2027-06-30"
        };
        if (ausente)
            periodo.Remove(campo);
        else
            periodo[campo] = Guid.CreateVersion7();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/periodos-academicos/{_periodoId}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(periodo)));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http, new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Dependencia.Should().Be("MS-PLT: periodo académico");
    }

    [Theory]
    [InlineData("2027-02-01", false)]
    [InlineData("2027-02-02", true)]
    public async Task PlanDeUnDiaExigePeriodoInstitucionalConFinPosteriorAlInicio(
        string finPeriodo, bool valido)
    {
        using var servidor = WireMockServer.Start();
        const string fecha = "2027-02-01";
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoId,
                    frecuencia = "SEMESTRAL",
                    destinatario = "INSTITUCION",
                    fechaInicio = fecha,
                    fechaFin = fecha,
                    cuotas = new[] { new { numeroCuota = 1, fechaProgramada = fecha, monto = 80m } }
                })));
        ConfigurarPeriodo(servidor, _periodoId, fecha, finPeriodo);
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http, new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        if (valido)
            (await accion()).Should().NotBeNull();
        else
            (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>())
                .Which.Dependencia.Should().Be("MS-PLT: periodo académico");
    }

    [Fact]
    public async Task PlanFallaCerradoSiMsPltNoConfirmaElPeriodo()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-desembolsos")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(PlanJson(_programaId, _periodoId)));
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/periodos-academicos/{_periodoId}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanDesembolsoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static void ConfigurarPeriodo(WireMockServer servidor, Guid periodoId,
        string inicio, string fin)
    {
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/periodos-academicos/{periodoId}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    id = periodoId,
                    periodoAcademicoId = periodoId,
                    fechaInicio = inicio,
                    fechaFin = fin
                })));
    }

    private static string PlanJson(Guid programaId, Guid periodoId)
        => JsonSerializer.Serialize(new
        {
            programaBecaId = programaId,
            periodoAcademicoId = periodoId,
            frecuencia = "MENSUAL",
            destinatario = "BECARIO",
            fechaInicio = "2027-01-01",
            fechaFin = "2027-06-30",
            cuotas = new[]
            {
                new { numeroCuota = 1, fechaProgramada = "2027-02-01", monto = 40m },
                new { numeroCuota = 2, fechaProgramada = "2027-03-01", monto = 40m }
            }
        });

    private static HttpClient CrearHttp(string? url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return new HttpClient
        {
            BaseAddress = new Uri(url.TrimEnd('/') + "/"),
            // Margen para WireMock bajo carga de CI. Estas pruebas verifican el contrato HTTP, no la latencia.
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => "correlacion-contrato";
    }
}
