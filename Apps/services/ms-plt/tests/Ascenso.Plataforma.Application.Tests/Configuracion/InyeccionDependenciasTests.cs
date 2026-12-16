using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.Application.Tests.Configuracion;

public sealed class InyeccionDependenciasTests
{
    [Fact]
    public void AgregarAplicacionPlataforma_RetornaColeccionDeServiciosValida()
    {
        // Arrange
        var servicios = new ServiceCollection();

        // Act
        var resultado = servicios.AgregarAplicacionPlataforma();
        using var proveedor = resultado.BuildServiceProvider();

        // Assert
        resultado.Should().BeSameAs(servicios);
        proveedor.Should().NotBeNull();
    }
}
