using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.Convocatorias;

public sealed class ConvocatoriaMapeadorTests
{
    [Fact]
    public void Debe_MapearConvocatoriaAbierta_Cuando_SeInvocaADto()
    {
        var universidadId = Guid.NewGuid();
        var carreraId = Guid.NewGuid();
        var docId = Guid.NewGuid();
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);

        var origen = new ConvocatoriaAbiertaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria General",
            Guid.NewGuid(),
            apertura,
            cierre,
            cierre.AddDays(2),
            cierre.AddDays(3),
            cierre.AddDays(10),
            true,
            30,
            new CriteriosElegibilidadConvocatoria(15.5m, 18, 28, 1200m, [universidadId], [carreraId]),
            [
                new DocumentoRequeridoConvocatoria(
                    docId,
                    "IDENTIDAD",
                    "Cédula",
                    "Copia legible",
                    true,
                    ["application/pdf", "image/jpeg"],
                    5)
            ]);

        var dto = origen.ADto();

        dto.Id.Should().Be(origen.Id);
        dto.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        dto.Codigo.Should().Be("CONV-2026-01");
        dto.PeriodoAcademicoId.Should().Be(origen.PeriodoAcademicoId);
        dto.RequiereRevisionDocumentalPrevia.Should().BeTrue();
        dto.CuposAsignados.Should().Be(30);
        dto.CriteriosElegibilidad.PromedioMinimo.Should().Be(15.5m);
        dto.CriteriosElegibilidad.UniversidadesPermitidasIds.Should().Equal(universidadId);
        dto.CriteriosElegibilidad.CarrerasPermitidasIds.Should().Equal(carreraId);
        dto.DocumentosRequeridos.Should().ContainSingle(d =>
            d.Id == docId
            && d.TipoDocumento == "IDENTIDAD"
            && d.Obligatorio
            && d.TiposMimePermitidos.Count == 2);
    }

    [Theory]
    [InlineData(EstadoConvocatoria.Publicada, true, "PUBLICADA", true)]
    [InlineData(EstadoConvocatoria.Publicada, false, "PUBLICADA", false)]
    [InlineData(EstadoConvocatoria.Cerrada, true, "CERRADA", false)]
    public void Debe_MapearConvocatoriaPublicaConEstadoYBanderaAbierta(
        EstadoConvocatoria estado,
        bool dentroDeVentana,
        string estadoEsperado,
        bool abiertaEsperada)
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var cierre = new DateTimeOffset(2026, 12, 21, 3, 59, 59, TimeSpan.Zero);
        var ahora = dentroDeVentana ? apertura.AddDays(2) : cierre.AddMinutes(1);

        var origen = new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria General",
            Guid.NewGuid(),
            estado,
            apertura,
            cierre,
            cierre.AddDays(2),
            cierre.AddDays(3),
            cierre.AddDays(10),
            false,
            15,
            new CriteriosElegibilidadConvocatoria(14m, 17, 25, 900m, [Guid.NewGuid()], [Guid.NewGuid()]),
            [],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));

        var dto = origen.ADtoPublico(ahora);

        dto.Estado.Should().Be(estadoEsperado);
        dto.AbiertaParaPostulacion.Should().Be(abiertaEsperada);
        dto.FechaPublicacion.Should().Be(origen.FechaPublicacion);
    }
}
