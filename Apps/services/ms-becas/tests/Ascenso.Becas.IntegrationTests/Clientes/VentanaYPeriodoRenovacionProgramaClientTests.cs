using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

[Collection(nameof(ColeccionWireMock))]
public sealed class VentanaYPeriodoRenovacionProgramaClientTests
{
    private readonly Guid _programaId = Guid.CreateVersion7();
    private readonly Guid _periodoOrigenId = Guid.CreateVersion7();
    private readonly Guid _periodoSiguienteId = Guid.CreateVersion7();

    [Fact]
    public async Task LeeVentanaOficialConPoliticaTardiaExplicita()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoSiguienteId,
                    ventanaRenovacionInicio = "2027-05-01",
                    ventanaRenovacionFin = "2027-05-31",
                    activo = true,
                    permiteRenovacionTardiaExcepcional = false
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new VentanaRenovacionProgramaClient(http, new CorrelacionFija());

        var ventana = await cliente.ObtenerAsync(_programaId, _periodoSiguienteId);

        ventana.Should().NotBeNull();
        ventana!.PermiteRenovacionTardiaExcepcional.Should().BeFalse();
        servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!.Path
            .Should().Be($"/internal/v1/programas/{_programaId}/periodos/{_periodoSiguienteId}/renovacion");
    }

    [Fact]
    public async Task LeePeriodoSiguienteSinInferirSecuencia()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoOrigenId = _periodoOrigenId,
                    periodoSiguienteId = _periodoSiguienteId,
                    ventana = new
                    {
                        periodoAcademicoId = _periodoSiguienteId,
                        ventanaRenovacionInicio = "2027-05-01",
                        ventanaRenovacionFin = "2027-05-31",
                        activo = true,
                        permiteRenovacionTardiaExcepcional = false
                    }
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PeriodoSiguienteRenovacionProgramaClient(http,
            new CorrelacionFija());

        var siguiente = await cliente.ObtenerAsync(_programaId, _periodoOrigenId);

        siguiente.Should().NotBeNull();
        siguiente!.PeriodoSiguienteId.Should().Be(_periodoSiguienteId);
        siguiente.Ventana.Fin.Should().Be(new DateOnly(2027, 5, 31));
    }

    [Fact]
    public async Task RechazaVentanaSinPoliticaTardiaDefinida()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoSiguienteId,
                    ventanaRenovacionInicio = "2027-05-01",
                    ventanaRenovacionFin = "2027-05-31",
                    activo = true
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new VentanaRenovacionProgramaClient(http, new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoSiguienteId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task RechazaSiguienteSiVentanaCorrespondeAOtroPeriodo()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoOrigenId = _periodoOrigenId,
                    periodoSiguienteId = _periodoSiguienteId,
                    ventana = new
                    {
                        periodoAcademicoId = _periodoOrigenId,
                        ventanaRenovacionInicio = "2027-05-01",
                        ventanaRenovacionFin = "2027-05-31",
                        activo = true,
                        permiteRenovacionTardiaExcepcional = false
                    }
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PeriodoSiguienteRenovacionProgramaClient(http,
            new CorrelacionFija());

        var accion = () => cliente.ObtenerAsync(_programaId, _periodoOrigenId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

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
