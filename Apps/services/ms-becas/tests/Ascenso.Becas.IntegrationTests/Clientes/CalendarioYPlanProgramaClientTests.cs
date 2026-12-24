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

    [Fact]
    public async Task CalendarioLeeFechaOficialYPropagaCorrelacion()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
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
        peticion.Path.Should().Be(
            $"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/calendario-academico");
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single()
            .Should().Be("correlacion-contrato");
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
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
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
            Timeout = TimeSpan.FromSeconds(3)
        };
    }

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => "correlacion-contrato";
    }
}
