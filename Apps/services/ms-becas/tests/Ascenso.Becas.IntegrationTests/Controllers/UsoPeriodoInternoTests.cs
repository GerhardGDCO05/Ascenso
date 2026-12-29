using System.Net;
using System.Net.Http.Json;
using Ascenso.Becas.Api.Controllers.v1;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Controllers;

public sealed class UsoPeriodoInternoTests(OfertasBecaApiFactory fabrica) : IClassFixture<OfertasBecaApiFactory>
{
    [Theory]
    [InlineData("ms-plt-internal", "becas.internal.read", HttpStatusCode.OK)]
    [InlineData("ms-plt-internal", "otro", HttpStatusCode.Forbidden)]
    [InlineData("ms-pos-internal", "becas.internal.read", HttpStatusCode.Forbidden)]
    public async Task SoloPlataformaConScopePuedeConsultar(string servicio, string scope, HttpStatusCode esperado)
    {
        var periodo = Guid.NewGuid();
        var consulta = Substitute.For<IConsultaUsoPeriodo>();
        consulta.EstaEnUsoAsync(periodo, Arg.Any<CancellationToken>()).Returns(true);
        using var host = fabrica.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton(consulta)));
        using var cliente = host.CreateClient();
        var ruta = $"/internal/v1/becas/periodos/{periodo:D}/uso";
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        cliente.DefaultRequestHeaders.Add("X-Test-Cliente", servicio);
        cliente.DefaultRequestHeaders.Add("X-Test-Scopes", scope);

        using var respuesta = await cliente.GetAsync(ruta);
        respuesta.StatusCode.Should().Be(esperado);
        if (esperado == HttpStatusCode.OK)
        {
            (await respuesta.Content.ReadFromJsonAsync<UsoPeriodoInternoController.UsoPeriodoDto>())
                .Should().Be(new UsoPeriodoInternoController.UsoPeriodoDto(periodo, true));
        }
        else
        {
            await consulta.DidNotReceiveWithAnyArgs().EstaEnUsoAsync(default, default);
        }
    }
}
