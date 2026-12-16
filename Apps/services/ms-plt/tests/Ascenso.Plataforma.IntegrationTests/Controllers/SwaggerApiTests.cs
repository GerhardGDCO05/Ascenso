using System.Net;
using System.Text.Json;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

public sealed class SwaggerApiTests : IClassFixture<PlataformaWebApplicationFactory>
{
    private readonly PlataformaWebApplicationFactory _fabricaBase;

    public SwaggerApiTests(PlataformaWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task GetSwaggerJson_EnDevelopment_Retorna200OkConDocumentoV1Valido()
    {
        // Arrange
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
        });
        using var cliente = fabrica.CreateClient();

        // Act
        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("info").GetProperty("title").GetString()
            .Should().Be("Ascenso Plataforma API");
    }
}
