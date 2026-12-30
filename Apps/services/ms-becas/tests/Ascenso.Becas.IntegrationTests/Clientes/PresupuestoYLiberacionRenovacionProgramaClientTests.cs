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
public sealed class PresupuestoYLiberacionRenovacionProgramaClientTests
{
    private readonly Guid _programaId = Guid.CreateVersion7();
    private readonly Guid _periodoId = Guid.CreateVersion7();
    private readonly Guid _becaId = Guid.CreateVersion7();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsultaDisponibilidadExplicitaSinConfundirlaConReserva(bool disponible)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoId,
                    montoSolicitado = 125.50m,
                    tieneDisponibilidad = disponible
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PresupuestoRenovacionProgramaClient(http,
            new CorrelacionFija());

        (await cliente.TieneDisponibilidadAsync(_programaId, _periodoId,
                125.50m, 75.5m)).Should().Be(disponible);
        var peticion = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!;
        peticion.Path.Should().Be(
            $"/internal/v1/programas/{_programaId}/periodos/{_periodoId}/disponibilidad-renovacion");
        peticion.Query!["montoSolicitado"]!.Single().Should().Be("125.50");
        peticion.Query!["saldoAnterior"]!.Single().Should().Be("75.50");
        peticion.Headers![CorrelacionConstantes.Encabezado]!.Single()
            .Should().Be("correlacion-renovacion-financiera");
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "no-json")]
    [InlineData(503, "")]
    public async Task ConsultaFallaCerradoSinDisponibilidadVerificable(
        int estado, string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(cuerpo));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PresupuestoRenovacionProgramaClient(http,
            new CorrelacionFija());

        var accion = () => cliente.TieneDisponibilidadAsync(_programaId,
            _periodoId, 125.50m);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task ConsultaRechazaMontoDistinto()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    programaBecaId = _programaId,
                    periodoAcademicoId = _periodoId,
                    montoSolicitado = 125.51m,
                    tieneDisponibilidad = true
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new PresupuestoRenovacionProgramaClient(http,
            new CorrelacionFija());

        var accion = () => cliente.TieneDisponibilidadAsync(_programaId,
            _periodoId, 125.50m);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LiberaCupoOcupadoConLaMismaClaveAlReintentar(bool acuseValido)
    {
        using var servidor = WireMockServer.Start();
        var reservaId = Guid.CreateVersion7();
        var clave = $"concluir-beca-{_becaId}-{_periodoId}";
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    liberacionId = Guid.CreateVersion7(),
                    programaBecaId = _programaId,
                    becaId = _becaId,
                    periodoAcademicoId = _periodoId,
                    claveIdempotencia = clave,
                    reservaId,
                    montoPendiente = acuseValido ? 500m : 0m,
                    estado = "LIBERADO"
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new LiberacionCupoProgramaClient(http,
            new CorrelacionFija());

        if (!acuseValido)
        {
            await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
                cliente.LiberarPorConclusionAsync(_programaId, _becaId, _periodoId, reservaId, 500m));
            return;
        }
        (await cliente.LiberarPorConclusionAsync(_programaId, _becaId,
            _periodoId, reservaId, 500m)).Should().BeTrue();
        (await cliente.LiberarPorConclusionAsync(_programaId, _becaId,
            _periodoId, reservaId, 500m)).Should().BeTrue();

        servidor.LogEntries.Should().HaveCount(2);
        foreach (var entrada in servidor.LogEntries)
        {
            var peticion = entrada.RequestMessage!;
            peticion.Path.Should().Be(
                $"/internal/v1/programas/{_programaId}/cupos/{_becaId}/liberaciones");
            peticion.Headers!["Idempotency-Key"]!.Single().Should().Be(clave);
            peticion.Headers[CorrelacionConstantes.Encabezado]!.Single()
                .Should().Be("correlacion-renovacion-financiera");
            using var cuerpo = JsonDocument.Parse(peticion.Body!);
            cuerpo.RootElement.GetProperty("periodoAcademicoId").GetGuid()
                .Should().Be(_periodoId);
            cuerpo.RootElement.GetProperty("reservaId").GetGuid().Should().Be(reservaId);
            cuerpo.RootElement.GetProperty("montoPendiente").GetDecimal().Should().Be(500m);
            cuerpo.RootElement.GetProperty("motivo").GetString()
                .Should().Be("CONCLUSION_RENOVACION");
        }
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "no-json")]
    [InlineData(204, "")]
    [InlineData(409, "{}")]
    public async Task LiberacionFallaCerradoSinAcusePositivo(int estado,
        string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(cuerpo));
        using var http = CrearHttp(servidor.Url);
        var cliente = new LiberacionCupoProgramaClient(http,
            new CorrelacionFija());

        var accion = () => cliente.LiberarPorConclusionAsync(_programaId,
            _becaId, _periodoId);
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task LiberacionRechazaAcuseDeOtraBeca()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBody(JsonSerializer.Serialize(new
                {
                    liberacionId = Guid.CreateVersion7(),
                    programaBecaId = _programaId,
                    becaId = Guid.CreateVersion7(),
                    periodoAcademicoId = _periodoId,
                    claveIdempotencia = $"concluir-beca-{_becaId}-{_periodoId}",
                    estado = "LIBERADO"
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new LiberacionCupoProgramaClient(http,
            new CorrelacionFija());

        var accion = () => cliente.LiberarPorConclusionAsync(_programaId,
            _becaId, _periodoId);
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
        public string CorrelationId => "correlacion-renovacion-financiera";
    }
}
