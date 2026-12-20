using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class ServiceTokenOptionsTests
{
    [Fact]
    public void Debe_LeerConfiguracionExplicita_Cuando_TokenEndpointEstaDefinido()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:ServiceToken:TokenEndpoint"] = "https://auth.local/realms/ascenso/token",
                ["Keycloak:ServiceToken:ClientId"] = "ms-pos-client",
                ["Keycloak:ServiceToken:ClientSecret"] = "secreto",
                ["Keycloak:ServiceToken:MargenRenovacionSegundos"] = "45",
                ["Keycloak:ServiceToken:TimeoutSegundos"] = "5"
            })
            .Build();

        var opciones = ServiceTokenOptions.Leer(configuracion);

        opciones.TokenEndpoint.Should().Be("https://auth.local/realms/ascenso/token");
        opciones.ClientId.Should().Be("ms-pos-client");
        opciones.ClientSecret.Should().Be("secreto");
        opciones.MargenRenovacionSegundos.Should().Be(45);
        opciones.TimeoutSegundos.Should().Be(5);
    }

    [Fact]
    public void Debe_DerivarTokenEndpointDesdeServiceTokenAuthority_Cuando_EndpointEstaVacio()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:ServiceToken:Authority"] = "https://auth.local/realms/ascenso/",
                ["Keycloak:Authority"] = "https://auth.fallback/realms/otro"
            })
            .Build();

        var opciones = ServiceTokenOptions.Leer(configuracion);

        opciones.TokenEndpoint.Should().Be("https://auth.local/realms/ascenso/protocol/openid-connect/token");
        opciones.MargenRenovacionSegundos.Should().Be(30);
        opciones.TimeoutSegundos.Should().Be(3);
    }

    [Fact]
    public void Debe_DerivarTokenEndpointDesdeKeycloakAuthority_Cuando_ServiceTokenAuthorityEstaVacia()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:Authority"] = "https://auth.local/realms/ascenso"
            })
            .Build();

        var opciones = ServiceTokenOptions.Leer(configuracion);

        opciones.TokenEndpoint.Should().Be("https://auth.local/realms/ascenso/protocol/openid-connect/token");
    }
}
