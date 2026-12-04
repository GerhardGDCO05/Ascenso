using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Convocatorias.Consultas;

public sealed class ObtenerConvocatoriaPublicaQueryHandlerTests
{
    private readonly IConvocatoriasClient _cliente = Substitute.For<IConvocatoriasClient>();
    private readonly ObtenerConvocatoriaPublicaQueryValidator _validator = new();

    [Fact]
    public async Task Debe_RetornarAbiertaTrue_Cuando_EstaPublicadaDentroDeVentana()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(EstadoConvocatoria.Publicada, apertura, cierre);

        _cliente.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(apertura.AddDays(3)));

        var resultado = await handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(convocatoria.Id));

        resultado.Id.Should().Be(convocatoria.Id);
        resultado.Estado.Should().Be("PUBLICADA");
        resultado.AbiertaParaPostulacion.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RetornarAbiertaFalse_Cuando_EstaPublicadaFueraDeVentana()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(EstadoConvocatoria.Publicada, apertura, cierre);

        _cliente.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(cierre.AddSeconds(1)));

        var resultado = await handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(convocatoria.Id));

        resultado.Estado.Should().Be("PUBLICADA");
        resultado.AbiertaParaPostulacion.Should().BeFalse();
    }

    [Fact]
    public async Task Debe_RetornarCerradaConAbiertaFalse_Cuando_EstaCerrada()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(EstadoConvocatoria.Cerrada, apertura, cierre);

        _cliente.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(apertura.AddDays(1)));

        var resultado = await handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(convocatoria.Id));

        resultado.Estado.Should().Be("CERRADA");
        resultado.AbiertaParaPostulacion.Should().BeFalse();
    }

    [Theory]
    [InlineData(EstadoConvocatoria.Borrador)]
    [InlineData(EstadoConvocatoria.Cancelada)]
    public async Task Debe_LanzarConvocatoriaNoEncontrada_Cuando_EstadoNoEsVisible(
        EstadoConvocatoria estado)
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(estado, apertura, cierre);

        _cliente.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(apertura));

        var accion = () => handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(convocatoria.Id));

        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
    }

    [Fact]
    public async Task Debe_LanzarConvocatoriaNoEncontrada_Cuando_ClienteRetornaNull()
    {
        var convocatoriaId = Guid.NewGuid();
        _cliente.ObtenerPorIdAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((ConvocatoriaInformacion?)null);

        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));

        var accion = () => handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(convocatoriaId));

        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
    }

    [Fact]
    public async Task Debe_LanzarValidationException_Cuando_ConvocatoriaIdEsVacio()
    {
        var handler = new ObtenerConvocatoriaPublicaQueryHandler(
            _cliente,
            _validator,
            new RelojFijo(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));

        var accion = () => handler.HandleAsync(new ObtenerConvocatoriaPublicaQuery(Guid.Empty));

        await accion.Should().ThrowAsync<ValidationException>();
        await _cliente.DidNotReceiveWithAnyArgs().ObtenerPorIdAsync(default, default);
    }

    private static ConvocatoriaInformacion CrearConvocatoria(
        EstadoConvocatoria estado,
        DateTimeOffset apertura,
        DateTimeOffset cierre)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria 2026-I",
            Guid.NewGuid(),
            estado,
            apertura,
            cierre,
            cierre.AddDays(2),
            cierre.AddDays(3),
            cierre.AddDays(10),
            true,
            20,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [Guid.NewGuid()], [Guid.NewGuid()]),
            [],
            estado == EstadoConvocatoria.Borrador ? null : apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
