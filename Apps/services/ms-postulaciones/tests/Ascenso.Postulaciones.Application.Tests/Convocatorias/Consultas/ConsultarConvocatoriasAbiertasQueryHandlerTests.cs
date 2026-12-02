using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Convocatorias.Consultas;

public sealed class ConsultarConvocatoriasAbiertasQueryHandlerTests
{
    [Fact]
    public async Task Debe_RetornarListaMapeada_Cuando_ExistenConvocatoriasAbiertas()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        var items = new[]
        {
            CrearAbierta("CONV-01"),
            CrearAbierta("CONV-02")
        };
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(items);

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(cliente);

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        resultado.Should().HaveCount(2);
        resultado.Select(x => x.Codigo).Should().Equal("CONV-01", "CONV-02");
    }

    [Fact]
    public async Task Debe_RetornarListaVacia_Cuando_NoHayConvocatoriasAbiertas()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ConvocatoriaAbiertaInformacion>());

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(cliente);

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task Debe_PropagarDependenciaNoDisponible_Cuando_FallaElCliente()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(cliente);

        var accion = () => handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static ConvocatoriaAbiertaInformacion CrearAbierta(string codigo)
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);

        return new ConvocatoriaAbiertaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            codigo,
            $"Nombre {codigo}",
            Guid.NewGuid(),
            apertura,
            cierre,
            cierre.AddDays(1),
            cierre.AddDays(2),
            cierre.AddDays(8),
            true,
            10,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [Guid.NewGuid()], [Guid.NewGuid()]),
            []);
    }
}
