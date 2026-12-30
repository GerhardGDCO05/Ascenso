using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

[Collection(nameof(ColeccionWireMock))]
public sealed class PlanNuevoPeriodoProgramaClientTests
{
    private readonly Guid _programaId = Guid.CreateVersion7();
    private readonly Guid _periodoId = Guid.CreateVersion7();

    [Fact]
    public async Task LeeSnapshotsYCuotasDelPeriodoOficial()
    {
        using var servidor = WireMockServer.Start();
        ConfigurarPlan(servidor, PlanJson());
        ConfigurarPeriodo(servidor, _periodoId, "2027-01-01", "2027-06-30");
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http,
            new CorrelacionFija());

        var plan = await cliente.ObtenerAsync(_programaId, _periodoId);

        plan.Should().NotBeNull();
        plan!.NombrePrograma.Should().Be("Programa nuevo");
        plan.PermiteAcumulacion.Should().BeTrue();
        plan.CostoMatriculaReferenciaId.Should().NotBeEmpty();
        plan.MontoReferenciaMatricula.Should().Be(2000m);
        plan.Cobertura.Modalidad.Should().Be(TipoCobertura.MontoFijo);
        plan.Condiciones.ConsecuenciaIncumplimiento
            .Should().Be(ConsecuenciaPermanencia.Suspension);
        plan.Cuotas.Sum(cuota => cuota.Monto).Should().Be(1600m);
        servidor.LogEntries.Should().HaveCount(2);
        servidor.LogEntries.Select(entrada => entrada.RequestMessage!.Path)
            .Should().Contain($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-renovacion")
            .And.Contain($"/internal/v1/periodos-academicos/{_periodoId}");
        servidor.LogEntries.SelectMany(entrada => entrada.RequestMessage!.Headers![
                CorrelacionConstantes.Encabezado]!)
            .Should().OnlyContain(valor => valor == "correlacion-renovacion");
    }

    [Theory]
    [InlineData("programa-ajeno")]
    [InlineData("periodo-ajeno")]
    [InlineData("nombre-ausente")]
    [InlineData("acumulacion-ausente")]
    [InlineData("arancel-no-vigente")]
    [InlineData("arancel-otro-periodo")]
    [InlineData("arancel-monto-invalido")]
    [InlineData("cobertura-desconocida")]
    [InlineData("condiciones-incompletas")]
    [InlineData("firma-sin-plantilla")]
    [InlineData("cuotas-total-inconsistente")]
    [InlineData("cuota-fuera-de-plan")]
    public async Task RechazaPlanIncompletoOInconsistente(string defecto)
    {
        var plan = PlanJson();
        switch (defecto)
        {
            case "programa-ajeno":
                plan["programaBecaId"] = Guid.CreateVersion7();
                break;
            case "periodo-ajeno":
                plan["periodoAcademicoId"] = Guid.CreateVersion7();
                break;
            case "nombre-ausente":
                plan.Remove("nombrePrograma");
                break;
            case "acumulacion-ausente":
                plan.Remove("permiteAcumulacion");
                break;
            case "arancel-no-vigente":
                plan["costoMatricula"]!["estado"] = "HISTORICO";
                break;
            case "arancel-otro-periodo":
                plan["costoMatricula"]!["periodoAcademicoId"] =
                    Guid.CreateVersion7();
                break;
            case "arancel-monto-invalido":
                plan["costoMatricula"]!["montoReferenciaMatricula"] = -1m;
                break;
            case "cobertura-desconocida":
                plan["politicaCobertura"]!["modalidad"] = "OTRA";
                break;
            case "condiciones-incompletas":
                plan["condicionesPermanencia"]!.AsObject()
                    .Remove("promedioMinimoRenovacion");
                break;
            case "firma-sin-plantilla":
                plan["requiereNuevaFirma"] = true;
                plan["urlPlantillaCompromiso"] = null;
                break;
            case "cuotas-total-inconsistente":
                plan["cuotas"]![0]!["monto"] = 100m;
                break;
            case "cuota-fuera-de-plan":
                plan["cuotas"]![0]!["fechaProgramada"] = "2028-01-01";
                break;
        }
        using var servidor = WireMockServer.Start();
        ConfigurarPlan(servidor, plan);
        ConfigurarPeriodo(servidor, _periodoId, "2027-01-01", "2027-06-30");
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData("2027-02-01", "2027-06-30")]
    [InlineData("2027-01-01", "2027-05-31")]
    public async Task RechazaFechasFueraDelPeriodoInstitucional(
        string inicio, string fin)
    {
        using var servidor = WireMockServer.Start();
        ConfigurarPlan(servidor, PlanJson());
        ConfigurarPeriodo(servidor, _periodoId, inicio, fin);
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData("id")]
    [InlineData("periodoAcademicoId")]
    public async Task RechazaIdentidadContradictoriaDelPeriodoSucesor(string campo)
    {
        using var servidor = WireMockServer.Start();
        ConfigurarPlan(servidor, PlanJson());
        var periodo = new JsonObject
        {
            ["id"] = _periodoId,
            ["periodoAcademicoId"] = _periodoId,
            ["fechaInicio"] = "2027-01-01",
            ["fechaFin"] = "2027-06-30"
        };
        periodo[campo] = Guid.CreateVersion7();
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/periodos-academicos/{_periodoId}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody(periodo.ToJsonString()));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http, new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Dependencia.Should().Be("MS-PLT: periodo académico");
    }

    [Fact]
    public async Task RechazaPeriodoSucesorSinDuracionAunqueElPlanQuepaEnUnDia()
    {
        using var servidor = WireMockServer.Start();
        const string fecha = "2027-02-01";
        var plan = PlanJson();
        plan["fechaInicio"] = fecha;
        plan["fechaFin"] = fecha;
        plan["cuotas"] = JsonSerializer.SerializeToNode(new[]
        {
            new { numeroCuota = 1, fechaProgramada = fecha, monto = 1600m }
        });
        ConfigurarPlan(servidor, plan);
        ConfigurarPeriodo(servidor, _periodoId, fecha, fecha);
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http, new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Dependencia.Should().Be("MS-PLT: periodo académico");
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "no-json")]
    [InlineData(503, "")]
    public async Task FallaCerradoSiMsPrgNoConfirmaElPlan(int estado, string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(cuerpo));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task NoInfierePeriodoSiMsPltNoLoConfirma()
    {
        using var servidor = WireMockServer.Start();
        ConfigurarPlan(servidor, PlanJson());
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/periodos-academicos/{_periodoId}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PlanNuevoPeriodoProgramaClient(http, http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private JsonObject PlanJson()
        => JsonSerializer.SerializeToNode(new
        {
            programaBecaId = _programaId,
            periodoAcademicoId = _periodoId,
            nombrePrograma = "Programa nuevo",
            permiteAcumulacion = true,
            costoMatricula = new
            {
                costoMatriculaReferenciaId = Guid.CreateVersion7(),
                periodoAcademicoId = _periodoId,
                montoReferenciaMatricula = 2000m,
                moneda = "USD",
                numeroVersion = 2,
                fechaVigenciaDesde = "2026-12-01",
                fechaVigenciaHasta = (string?)null,
                estado = "VIGENTE"
            },
            politicaCobertura = new
            {
                modalidad = "MONTO_FIJO",
                porcentajeCobertura = 0m,
                montoFijoPeriodo = 1600m,
                moneda = "USD"
            },
            condicionesPermanencia = new
            {
                promedioMinimoRenovacion = 15m,
                materiasMinimasAprobadas = 4,
                maximoMateriasReprobadas = 1,
                horasServicioPorPeriodo = 40,
                consecuenciaIncumplimiento = "SUSPENSION"
            },
            requiereCompromisoFirmado = false,
            requiereNuevaFirma = false,
            urlPlantillaCompromiso = (string?)null,
            frecuencia = "MENSUAL",
            destinatario = "BECARIO",
            fechaInicio = "2027-01-01",
            fechaFin = "2027-06-30",
            cuotas = new[]
            {
                new { numeroCuota = 1, fechaProgramada = "2027-02-01", monto = 800m },
                new { numeroCuota = 2, fechaProgramada = "2027-03-01", monto = 800m }
            }
        })!.AsObject();

    private void ConfigurarPlan(WireMockServer servidor, JsonObject plan)
        => servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/plan-renovacion")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(plan.ToJsonString()));

    private static void ConfigurarPeriodo(WireMockServer servidor, Guid periodoId,
        string inicio, string fin)
        => servidor.Given(Request.Create()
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

    private static HttpClient CrearHttp(string? url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return new HttpClient
        {
            BaseAddress = new Uri(url.TrimEnd('/') + "/"),
            Timeout = ColeccionWireMock.TiempoEsperaContrato
        };
    }

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => "correlacion-renovacion";
    }
}
