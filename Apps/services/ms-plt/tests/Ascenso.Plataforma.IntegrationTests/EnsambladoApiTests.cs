using System.Net;
using System.Text.Json;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;

namespace Ascenso.Plataforma.IntegrationTests;

public sealed class EnsambladoApiTests : IClassFixture<PlataformaWebApplicationFactory>
{
    private readonly PlataformaWebApplicationFactory _fabrica;

    public EnsambladoApiTests(PlataformaWebApplicationFactory fabrica)
    {
        _fabrica = fabrica;
    }

    [Fact]
    public async Task GetHealth_SinCadenaDeConexion_Retorna200OkConServicioMsPlt()
    {
        // Arrange
        using var cliente = _fabrica.CreateClient();

        // Act
        var respuesta = await cliente.GetAsync("/health");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("estado").GetString().Should().Be("saludable");
        documento.RootElement.GetProperty("servicio").GetString().Should().Be("ms-plt");
    }
}
