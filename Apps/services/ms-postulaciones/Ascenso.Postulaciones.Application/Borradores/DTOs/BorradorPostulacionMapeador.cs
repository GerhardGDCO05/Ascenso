using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Application.Borradores.DTOs;

public static class BorradorPostulacionMapeador
{
    public static BorradorPostulacionResumenDto AResumenDto(this BorradorPostulacion borrador)
    {
        ArgumentNullException.ThrowIfNull(borrador);

        return new BorradorPostulacionResumenDto(
            borrador.Id,
            borrador.PostulanteId,
            borrador.ConvocatoriaId,
            borrador.ProgramaBecaId,
            borrador.PeriodoAcademicoId,
            borrador.Estado.ACodigo(),
            borrador.FechaCreacion,
            borrador.FechaUltimaModificacion,
            borrador.Version);
    }

    public static DocumentoSoporteBorradorDto ADto(this DocumentoSoporteBorrador documento)
    {
        ArgumentNullException.ThrowIfNull(documento);

        return new DocumentoSoporteBorradorDto(
            documento.Id,
            documento.DocumentoRequeridoId,
            documento.NombreArchivoOriginal,
            documento.TipoMime,
            documento.TamanioBytes,
            documento.HashSha256,
            documento.FechaCarga);
    }

    public static BorradorPostulacionDto ADto(
        this BorradorPostulacion borrador,
        IReadOnlyList<DocumentoRequeridoConvocatoria>? documentosRequeridos = null)
    {
        ArgumentNullException.ThrowIfNull(borrador);

        var docs = (documentosRequeridos ?? [])
            .Select(d => new DocumentoRequeridoConvocatoriaDto(
                d.Id,
                d.TipoDocumento,
                d.Nombre,
                d.Descripcion,
                d.Obligatorio,
                d.TiposMimePermitidos.ToArray(),
                d.TamanioMaximoMb))
            .ToArray();

        var cargados = borrador.Documentos
            .Select(d => d.ADto())
            .ToArray();

        var idsObligatorios = docs
            .Where(d => d.Obligatorio)
            .Select(d => d.Id)
            .ToHashSet();

        var obligatoriosCargados = cargados
            .Count(d => idsObligatorios.Contains(d.DocumentoRequeridoId));

        return new BorradorPostulacionDto(
            borrador.Id,
            borrador.PostulanteId,
            borrador.ConvocatoriaId,
            borrador.ProgramaBecaId,
            borrador.PeriodoAcademicoId,
            borrador.Estado.ACodigo(),
            borrador.FechaCreacion,
            borrador.FechaUltimaModificacion,
            docs,
            cargados,
            obligatoriosCargados,
            idsObligatorios.Count,
            borrador.Version);
    }
}
