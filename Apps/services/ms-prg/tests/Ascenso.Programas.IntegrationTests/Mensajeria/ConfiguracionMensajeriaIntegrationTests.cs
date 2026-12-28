using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Infrastructure;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.IntegrationTests.Mensajeria;

public sealed class ConfiguracionMensajeriaIntegrationTests
{
    private const string CadenaConexionFicticia =
        "Host=localhost;Port=5432;Database=ascenso_test;Username=postgres;Password=postgres";

    [Fact]
    public async Task Debe_ConfigurarTransporteInMemory_Cuando_TransporteEsInMemory()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "InMemory"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        await using var provider = servicios.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBusControl>();
        bus.Should().NotBeNull();
    }

    [Fact]
    public async Task Debe_ConfigurarTransporteRabbitMq_Cuando_HostEstaConfigurado()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "RabbitMq",
                ["RabbitMq:Host"] = "rabbitmq",
                ["RabbitMq:Port"] = "5672",
                ["RabbitMq:VirtualHost"] = "/",
                ["RabbitMq:Username"] = "becas",
                ["RabbitMq:Password"] = "becas_local_only"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        await using var provider = servicios.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBusControl>();
        bus.Should().NotBeNull();
    }

    [Fact]
    public void Debe_FallarAlInicio_Cuando_TransporteEsRabbitMqSinHost()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "RabbitMq",
                ["RabbitMq:Host"] = ""
            })
            .Build();

        var servicios = new ServiceCollection();
        var accion = () => servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        accion.Should().Throw<InvalidOperationException>()
            .WithMessage("*RabbitMq:Host*");
    }

    [Fact]
    public void Debe_FallarAlInicio_Cuando_TransporteEsDesconocido()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "Kafka"
            })
            .Build();

        var servicios = new ServiceCollection();
        var accion = () => servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        accion.Should().Throw<InvalidOperationException>()
            .WithMessage("*Kafka*");
    }

    [Theory]
    [InlineData("InMemory")]
    [InlineData("RabbitMq")]
    public async Task Debe_MapearEventoIntegracionHechoReportableAlIntercambioDeAuditoria(string transporte)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = transporte,
                ["RabbitMq:Host"] = "rabbitmq",
                ["RabbitMq:Port"] = "5672",
                ["RabbitMq:VirtualHost"] = "/",
                ["RabbitMq:Username"] = "becas",
                ["RabbitMq:Password"] = "becas_local_only"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        await using var provider = servicios.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBus>();
        var entityName = bus.Topology.Publish<EventoIntegracion<HechoReportable>>()
            .TryGetPublishAddress(bus.Address, out var publishAddress);

        entityName.Should().BeTrue();
        publishAddress.Should().NotBeNull();
        publishAddress!.AbsolutePath.Should().EndWith("/Ascenso.Auditoria:HechoReportable");
    }

    [Theory]
    [InlineData("InMemory")]
    [InlineData("RabbitMq")]
    public async Task Debe_MapearPresupuestoProgramaConfirmadoAlIntercambioDeProgramas(string transporte)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = transporte,
                ["RabbitMq:Host"] = "rabbitmq",
                ["RabbitMq:Port"] = "5672",
                ["RabbitMq:VirtualHost"] = "/",
                ["RabbitMq:Username"] = "becas",
                ["RabbitMq:Password"] = "becas_local_only"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        await using var provider = servicios.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBus>();
        var entityName = bus.Topology.Publish<PresupuestoProgramaConfirmado>()
            .TryGetPublishAddress(bus.Address, out var publishAddress);

        entityName.Should().BeTrue();
        publishAddress.Should().NotBeNull();
        publishAddress!.AbsolutePath.Should().EndWith("/Ascenso.Programas:PresupuestoProgramaConfirmado");
    }

    [Theory]
    [InlineData("InMemory")]
    [InlineData("RabbitMq")]
    public async Task Debe_MapearEventoIntegracionMovimientoFinancieroProgramaAlIntercambioDeProgramas(string transporte)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = transporte,
                ["RabbitMq:Host"] = "rabbitmq",
                ["RabbitMq:Port"] = "5672",
                ["RabbitMq:VirtualHost"] = "/",
                ["RabbitMq:Username"] = "becas",
                ["RabbitMq:Password"] = "becas_local_only"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraProgramas(CadenaConexionFicticia, configuracion);

        await using var provider = servicios.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBus>();
        var entityName = bus.Topology.Publish<EventoIntegracion<MovimientoFinancieroPrograma>>()
            .TryGetPublishAddress(bus.Address, out var publishAddress);

        entityName.Should().BeTrue();
        publishAddress.Should().NotBeNull();
        publishAddress!.AbsolutePath.Should().EndWith("/Ascenso.Programas:MovimientoFinancieroPrograma");
    }
}
