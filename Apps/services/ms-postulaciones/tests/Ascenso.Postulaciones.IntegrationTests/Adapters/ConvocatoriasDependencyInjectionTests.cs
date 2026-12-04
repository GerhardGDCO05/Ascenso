using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class ConvocatoriasDependencyInjectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Debe_ResolverConvocatoriasClientYSeguridad_Cuando_SeRegistraInfraestructura(bool usaServiceToken)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Programas:UsaServiceToken"] = usaServiceToken ? "true" : "false",
                ["Keycloak:Authority"] = "https://auth.local/realms/ascenso",
                ["Keycloak:ServiceToken:ClientId"] = "ms-pos",
                ["Keycloak:ServiceToken:ClientSecret"] = "secreto"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=ascenso_postulaciones;Username=postgres;Password=postgres",
            configuracion);

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var cliente = alcance.ServiceProvider.GetRequiredService<IConvocatoriasClient>();
        var tokenProvider = alcance.ServiceProvider.GetRequiredService<ServiceTokenProvider>();

        cliente.Should().BeOfType<ConvocatoriasClient>();
        tokenProvider.Should().NotBeNull();
    }
}
