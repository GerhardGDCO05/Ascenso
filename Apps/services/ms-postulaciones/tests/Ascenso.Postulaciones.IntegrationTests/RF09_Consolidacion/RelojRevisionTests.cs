using Ascenso.Postulaciones.Api.Desarrollo;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

public sealed class RelojRevisionTests
{
    [Theory]
    [InlineData("Production", "2027-01-01")]
    [InlineData("Staging", "2027-01-01")]
    [InlineData("Development", null)]
    public void SinSimulacion_NoModificaLosServicios(string entorno, string? fecha)
    {
        var servicios = new ServiceCollection();
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(entorno);
        Assert.Null(RelojRevision.Configurar(servicios, host, fecha));
        Assert.Empty(servicios);
    }

    [Fact]
    public void Desarrollo_RespetaElCierreDeCaracasSinCambiarElRelojGlobal()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(TimeProvider.System);
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(Environments.Development);
        var ventana = new VentanaRevisionConvocatoria(Guid.NewGuid(), EstadoConvocatoriaExterna.Publicada,
            new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.FromHours(-4)),
            new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.FromHours(-4)));
        var antes = RelojRevision.Configurar(servicios, host, "2026-12-31")!;
        Assert.Equal(EstadoPeriodoRevision.Abierto, ventana.ObtenerEstadoPeriodoRevision(antes.GetUtcNow()));
        var despues = RelojRevision.Configurar(servicios, host, "2027-01-01")!;
        var inicio = new DateTimeOffset(2027, 1, 1, 13, 0, 0, TimeSpan.Zero);
        Assert.InRange(despues.GetUtcNow(), inicio, inicio.AddMinutes(1));
        Assert.Equal(EstadoPeriodoRevision.Cerrado, ventana.ObtenerEstadoPeriodoRevision(despues.GetUtcNow()));
        using var proveedor = servicios.BuildServiceProvider();
        Assert.Same(TimeProvider.System, proveedor.GetRequiredService<TimeProvider>());
        Assert.Throws<InvalidOperationException>(() => RelojRevision.Configurar(servicios, host, "2027-02-30"));
    }
}
