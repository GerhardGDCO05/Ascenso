using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Settings;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

/// <summary>
/// Colección secuencial para las pruebas HTTP con WireMock de MS-PLT, evitando contención
/// de arranque en frío bajo carga paralela sin relajar los timeouts productivos de 3 s (DEC-08).
/// </summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class ColeccionWireMock
{
    public const string Nombre = "WireMockPlataforma";

    public static WireMockServer IniciarServidorPrecalentado()
    {
        var servidor = WireMockServer.Start(new WireMockServerSettings
        {
            Urls = ["http://127.0.0.1:0"]
        });

        const string rutaPrecalentamiento = "/__warmup";
        servidor
            .Given(Request.Create().WithPath(rutaPrecalentamiento).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200));

        using var cliente = new HttpClient
        {
            BaseAddress = new Uri($"{servidor.Url!.TrimEnd('/')}/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(10)
        };
        cliente.GetAsync(rutaPrecalentamiento).GetAwaiter().GetResult();

        servidor.Reset();
        return servidor;
    }
}
