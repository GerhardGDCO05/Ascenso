using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

[Collection(nameof(ColeccionWireMock))]
public sealed class CuentaInstitucionalProgramaClientTests
{
    [Theory]
    [InlineData("programa")]
    [InlineData("periodo")]
    [InlineData("matricula")]
    [InlineData("universidad")]
    [InlineData("inactiva")]
    [InlineData("sinCifrar")]
    [InlineData("noAutorizado")]
    [InlineData("ausente")]
    public async Task RechazaCuentaNoVerificable(string fallo)
    {
        var programa = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var matricula = Guid.CreateVersion7();
        using var prg = WireMockServer.Start();
        prg.Given(Request.Create().UsingGet()
                .WithPath($"/internal/v1/programas/{programa}/periodos/{periodo}/cuenta-institucional")
                .WithParam("costoMatriculaReferenciaId", matricula.ToString())
                .WithHeader("X-Correlation-Id", "prueba"))
            .RespondWith(Response.Create().WithStatusCode(fallo switch
            {
                "noAutorizado" => 403,
                "ausente" => 404,
                _ => 200
            }).WithBodyAsJson(new
            {
                programaBecaId = fallo == "programa" ? Guid.CreateVersion7() : programa,
                periodoAcademicoId = fallo == "periodo" ? Guid.CreateVersion7() : periodo,
                costoMatriculaReferenciaId = fallo == "matricula" ? Guid.CreateVersion7() : matricula,
                universidadAliadaId = fallo == "universidad" ? Guid.Empty : Guid.CreateVersion7(),
                vigente = fallo != "inactiva",
                numeroCuentaCifrado = fallo == "sinCifrar" ? "texto" : "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQ=="
            }));
        using var http = new HttpClient { BaseAddress = new Uri(prg.Url!) };
        var cliente = new CuentaInstitucionalProgramaClient(http, new Correlacion());

        var error = await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
            cliente.ObtenerSnapshotCifradoAsync(programa, periodo, matricula));
        Assert.Equal(503, error.EstadoHttp);
        Assert.NotNull(Assert.Single(prg.LogEntries).MappingGuid);
    }

    private sealed class Correlacion : ICorrelacionContexto
    {
        public string CorrelationId => "prueba";
    }
}
