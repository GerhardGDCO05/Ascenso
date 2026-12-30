namespace Ascenso.Becas.IntegrationTests.Clientes;

// Evita arranques simultáneos de WireMock sin serializar el resto de las pruebas.
[CollectionDefinition(nameof(ColeccionWireMock))]
public sealed class ColeccionWireMock
{
    // Los casos de timeout usan su propio límite corto para provocar el fallo.
    public static readonly TimeSpan TiempoEsperaContrato = TimeSpan.FromSeconds(15);
}
