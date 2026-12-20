using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Application.Convocatorias.DTOs;

public static class ConvocatoriaMapeador
{
    public static ConvocatoriaAbiertaDto ADto(this ConvocatoriaAbiertaInformacion convocatoria)
    {
        ArgumentNullException.ThrowIfNull(convocatoria);

        return new ConvocatoriaAbiertaDto(
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.Codigo,
            convocatoria.Nombre,
            convocatoria.PeriodoAcademicoId,
            convocatoria.FechaApertura,
            convocatoria.FechaCierre,
            convocatoria.FechaLimiteSubsanacionDocumentos,
            convocatoria.FechaInicioEvaluacion,
            convocatoria.FechaCierreEvaluacion,
            convocatoria.RequiereRevisionDocumentalPrevia,
            convocatoria.CuposAsignados,
            convocatoria.CriteriosElegibilidad.ADto(),
            convocatoria.DocumentosRequeridos.Select(ADto).ToArray());
    }

    public static ConvocatoriaPublicaDto ADtoPublico(
        this ConvocatoriaInformacion convocatoria,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(convocatoria);

        return new ConvocatoriaPublicaDto(
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.Codigo,
            convocatoria.Nombre,
            convocatoria.PeriodoAcademicoId,
            convocatoria.Estado.ACodigo(),
            convocatoria.EstaAbiertaEn(ahora),
            convocatoria.FechaApertura,
            convocatoria.FechaCierre,
            convocatoria.FechaLimiteSubsanacionDocumentos,
            convocatoria.FechaInicioEvaluacion,
            convocatoria.FechaCierreEvaluacion,
            convocatoria.RequiereRevisionDocumentalPrevia,
            convocatoria.CuposAsignados,
            convocatoria.CriteriosElegibilidad.ADto(),
            convocatoria.DocumentosRequeridos.Select(ADto).ToArray(),
            convocatoria.FechaPublicacion);
    }

    private static CriteriosElegibilidadConvocatoriaDto ADto(
        this CriteriosElegibilidadConvocatoria criterios)
        => new(
            criterios.PromedioMinimo,
            criterios.EdadMinima,
            criterios.EdadMaxima,
            criterios.TopeIngresoFamiliar,
            criterios.UniversidadesPermitidasIds.ToArray(),
            criterios.CarrerasPermitidasIds.ToArray());

    private static DocumentoRequeridoConvocatoriaDto ADto(
        this DocumentoRequeridoConvocatoria documento)
        => new(
            documento.Id,
            documento.TipoDocumento,
            documento.Nombre,
            documento.Descripcion,
            documento.Obligatorio,
            documento.TiposMimePermitidos.ToArray(),
            documento.TamanioMaximoMb);
}
