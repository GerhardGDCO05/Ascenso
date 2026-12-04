using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Convocatorias;

public sealed class ConvocatoriaInformacionTests
{
    [Theory]
    [InlineData(EstadoConvocatoria.Borrador, false)]
    [InlineData(EstadoConvocatoria.Publicada, true)]
    [InlineData(EstadoConvocatoria.Cerrada, true)]
    [InlineData(EstadoConvocatoria.Cancelada, false)]
    public void Debe_EvaluarVisibilidadParaPostulantes_Cuando_EstadoVaria(
        EstadoConvocatoria estado,
        bool esperado)
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(estado, apertura, cierre);

        convocatoria.EsVisibleParaPostulantes().Should().Be(esperado);
    }

    [Fact]
    public void Debe_RetornarTrueEnVentanaYLimitesExactos_Cuando_EstaPublicada()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(EstadoConvocatoria.Publicada, apertura, cierre);

        convocatoria.EstaAbiertaEn(apertura).Should().BeTrue();
        convocatoria.EstaAbiertaEn(apertura.AddDays(5)).Should().BeTrue();
        convocatoria.EstaAbiertaEn(cierre).Should().BeTrue();
        convocatoria.EstaAbiertaEn(apertura.AddSeconds(-1)).Should().BeFalse();
        convocatoria.EstaAbiertaEn(cierre.AddSeconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Debe_RetornarFalseAunqueEsteEnVentana_Cuando_EstadoEsCerrada()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var convocatoria = CrearConvocatoria(EstadoConvocatoria.Cerrada, apertura, cierre);

        convocatoria.EstaAbiertaEn(apertura.AddDays(1)).Should().BeFalse();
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
            25,
            new CriteriosElegibilidadConvocatoria(
                15m,
                18,
                30,
                1000m,
                [Guid.NewGuid()],
                [Guid.NewGuid()]),
            [
                new DocumentoRequeridoConvocatoria(
                    Guid.NewGuid(),
                    "IDENTIDAD",
                    "Documento de identidad",
                    null,
                    true,
                    ["application/pdf"],
                    5)
            ],
            estado == EstadoConvocatoria.Borrador ? null : apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));
}
