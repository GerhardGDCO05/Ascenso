using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Becas.IntegrationTests.Controllers;

if (args.Length != 1)
{
    throw new ArgumentException("Indica la ruta de salida del documento OpenAPI.");
}

using var fabrica = new OfertasBecaApiFactory();
using var cliente = fabrica.CreateClient();
using var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");
respuesta.EnsureSuccessStatusCode();

var contenido = await respuesta.Content.ReadAsStringAsync();
var documento = JsonNode.Parse(contenido)?.AsObject()
    ?? throw new JsonException("El documento OpenAPI no es un objeto JSON.");
// El host de pruebas usa localhost; el contrato se publica sin fijar
// una dirección de despliegue que depende del entorno.
documento.Remove("servers");
var destino = Path.GetFullPath(args[0]);
Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
await File.WriteAllTextAsync(
    destino,
    JsonSerializer.Serialize(
        documento,
        new JsonSerializerOptions { WriteIndented = true })
    + Environment.NewLine);
