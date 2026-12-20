using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.Borradores;

public sealed class BorradorPostulacionMapeadorTests
{
    [Fact]
    public void Debe_MapearAResumenDto_Cuando_BorradorEsValido()
    {
        var postulanteId = Guid.NewGuid();
        var convocatoriaId = Guid.NewGuid();
        var programaBecaId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var fecha = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioId,
            fecha);

        var resumen = borrador.AResumenDto();

        resumen.Id.Should().Be(borrador.Id);
        resumen.PostulanteId.Should().Be(postulanteId);
        resumen.ConvocatoriaId.Should().Be(convocatoriaId);
        resumen.ProgramaBecaId.Should().Be(programaBecaId);
        resumen.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        resumen.Estado.Should().Be("EN_PROGRESO");
        resumen.FechaCreacion.Should().Be(fecha);
        resumen.FechaUltimaModificacion.Should().Be(fecha);
    }

    [Fact]
    public void Debe_MapearADtoConDocumentos_Cuando_SeProporcionanDocumentosRequeridos()
    {
        var borrador = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        var docId = Guid.NewGuid();
        var documentos = new[]
        {
            new DocumentoRequeridoConvocatoria(
                docId,
                "CERTIFICADO_NOTAS",
                "Certificado de Notas",
                "Original sellado",
                true,
                ["application/pdf"],
                5)
        };

        var dto = borrador.ADto(documentos);

        dto.Id.Should().Be(borrador.Id);
        dto.Estado.Should().Be("EN_PROGRESO");
        dto.DocumentosRequeridos.Should().ContainSingle();
        dto.DocumentosRequeridos[0].Id.Should().Be(docId);
        dto.DocumentosRequeridos[0].TipoDocumento.Should().Be("CERTIFICADO_NOTAS");
        dto.DocumentosRequeridos[0].TiposMimePermitidos.Should().Equal("application/pdf");
    }

    [Fact]
    public void Debe_MapearADtoConListaVacia_Cuando_DocumentosRequeridosEsNulo()
    {
        var borrador = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        var dto = borrador.ADto();

        dto.DocumentosRequeridos.Should().BeEmpty();
    }
}
