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
    private static readonly DateTimeOffset _ahoraVigente =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Debe_RetornarListaMapeada_Cuando_ExistenConvocatoriasAbiertasVigentes()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        var items = new[]
        {
            CrearAbierta("CONV-01"),
            CrearAbierta("CONV-02")
        };
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(items);

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(
            cliente,
            new RelojFijo(_ahoraVigente));

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        resultado.Should().HaveCount(2);
        resultado.Select(x => x.Codigo).Should().Equal("CONV-01", "CONV-02");
    }

    [Fact]
    public async Task Debe_ExcluirConvocatoriasFueraDeVentana_Cuando_SuperaronFechaCierreONoHanAbierto()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        var vigente = CrearAbierta(
            "CONV-VIGENTE",
            new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero));
        var vencida = CrearAbierta(
            "CONV-VENCIDA",
            new DateTimeOffset(2026, 11, 1, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 10, 11, 59, 59, TimeSpan.Zero));
        var futura = CrearAbierta(
            "CONV-FUTURA",
            new DateTimeOffset(2026, 12, 10, 12, 0, 1, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 31, 3, 59, 59, TimeSpan.Zero));

        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { vigente, vencida, futura });

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(
            cliente,
            new RelojFijo(_ahoraVigente));

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        resultado.Should().ContainSingle();
        resultado[0].Codigo.Should().Be("CONV-VIGENTE");
    }

    [Theory]
    [InlineData("2026-12-01T00:00:00-04:00", true)]
    [InlineData("2026-11-30T23:59:59-04:00", false)]
    [InlineData("2026-12-20T23:59:59-04:00", true)]
    [InlineData("2026-12-21T00:00:00-04:00", false)]
    public async Task Debe_RespetarBordesExactosUtcMenos4_Cuando_EvaluaVentanaDeRecepcion(
        string instanteTexto,
        bool debeIncluirse)
    {
        var instante = DateTimeOffset.Parse(instanteTexto, System.Globalization.CultureInfo.InvariantCulture);
        var apertura = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(-4));
        var cierre = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));

        var cliente = Substitute.For<IConvocatoriasClient>();
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { CrearAbierta("CONV-BORDE", apertura, cierre) });

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(
            cliente,
            new RelojFijo(instante));

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        if (debeIncluirse)
        {
            resultado.Should().ContainSingle(c => c.Codigo == "CONV-BORDE");
        }
        else
        {
            resultado.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Debe_RetornarListaVacia_Cuando_NoHayConvocatoriasAbiertas()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ConvocatoriaAbiertaInformacion>());

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(
            cliente,
            new RelojFijo(_ahoraVigente));

        var resultado = await handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task Debe_PropagarDependenciaNoDisponible_Cuando_FallaElCliente()
    {
        var cliente = Substitute.For<IConvocatoriasClient>();
        cliente.ConsultarAbiertasAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        var handler = new ConsultarConvocatoriasAbiertasQueryHandler(
            cliente,
            new RelojFijo(_ahoraVigente));

        var accion = () => handler.HandleAsync(new ConsultarConvocatoriasAbiertasQuery());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static ConvocatoriaAbiertaInformacion CrearAbierta(
        string codigo,
        DateTimeOffset? apertura = null,
        DateTimeOffset? cierre = null)
    {
        var fechaApertura = apertura ?? new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var fechaCierre = cierre ?? new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);

        return new ConvocatoriaAbiertaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            codigo,
            $"Nombre {codigo}",
            Guid.NewGuid(),
            fechaApertura,
            fechaCierre,
            fechaCierre.AddDays(1),
            fechaCierre.AddDays(2),
            fechaCierre.AddDays(8),
            true,
            10,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [Guid.NewGuid()], [Guid.NewGuid()]),
            []);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
