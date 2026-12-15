using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;

namespace Ascenso.Postulaciones.Application.Postulaciones.DTOs;

public static class PostulacionMapeador
{
    public static HistorialDocumentoPostulacionDto ADto(this HistorialDocumentoPostulacion historial)
    {
        ArgumentNullException.ThrowIfNull(historial);

        return new HistorialDocumentoPostulacionDto(
            historial.Id,
            historial.NumeroVersion,
            historial.NombreArchivoOriginal,
            historial.TipoMime,
            historial.TamanioBytes,
            historial.HashSha256,
            historial.Estado.ACodigo(),
            historial.Observacion,
            historial.UsuarioAutorId,
            historial.FechaCreacion);
    }

    public static DocumentoPostulacionDto ADto(
        this DocumentoPostulacion documento,
        DateTimeOffset? ahoraUtc = null,
        EstadoPostulacion? estadoPostulacion = null)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var puedeSubsanar = ahoraUtc.HasValue
            && (estadoPostulacion is null || estadoPostulacion == EstadoPostulacion.EnVerificacion)
            && documento.PuedeSubsanarseEn(ahoraUtc.Value);

        return new DocumentoPostulacionDto(
            documento.Id,
            documento.DocumentoRequeridoId,
            documento.NombreArchivoOriginal,
            documento.TipoMime,
            documento.TamanioBytes,
            documento.HashSha256,
            documento.FechaCarga,
            documento.Congelado,
            documento.Estado.ACodigo(),
            documento.VersionActual,
            documento.MotivoRechazo,
            documento.FechaLimiteCorreccion,
            puedeSubsanar,
            documento.Historial
                .OrderBy(h => h.NumeroVersion)
                .Select(h => h.ADto())
                .ToArray());
    }

    public static PostulacionDto ADto(
        this Postulacion postulacion,
        DateTimeOffset? ahoraUtc = null)
    {
        ArgumentNullException.ThrowIfNull(postulacion);

        return new PostulacionDto(
            postulacion.Id,
            postulacion.CodigoPostulacion,
            postulacion.BorradorPostulacionId,
            postulacion.PostulanteId,
            postulacion.ConvocatoriaId,
            postulacion.ProgramaBecaId,
            postulacion.PeriodoAcademicoId,
            postulacion.Estado.ACodigo(),
            postulacion.EstadoElegibilidadAutomatica.ACodigo(),
            postulacion.CausaNoElegibilidad?.ACodigo(),
            postulacion.JustificacionUltimaReapertura,
            postulacion.FechaUltimaReapertura,
            postulacion.FechaEnvio,
            postulacion.Documentos
                .OrderBy(d => d.FechaCarga)
                .Select(d => d.ADto(ahoraUtc, postulacion.Estado))
                .ToArray(),
            postulacion.UltimaVerificacionElegibilidad?.ADto());
    }

    public static DetalleReglaEvaluadaDto ADto(this DetalleReglaEvaluada detalle)
    {
        ArgumentNullException.ThrowIfNull(detalle);

        return new DetalleReglaEvaluadaDto(
            detalle.Codigo.ACodigo(),
            detalle.Cumple,
            detalle.EsExcluyente,
            detalle.ValorEsperado,
            detalle.ValorObtenido,
            detalle.Mensaje);
    }

    public static VerificacionElegibilidadDto ADto(this VerificacionElegibilidad verificacion)
    {
        ArgumentNullException.ThrowIfNull(verificacion);

        return new VerificacionElegibilidadDto(
            verificacion.Id,
            verificacion.PostulacionId,
            verificacion.FechaCreacion,
            verificacion.Resultado.ACodigo(),
            verificacion.EsElegible,
            verificacion.MotivoNoElegibilidad,
            verificacion.AnuladaPorCoordinador,
            verificacion.CoordinadorAnuladorId,
            verificacion.JustificacionAnulacion,
            verificacion.FechaAnulacion,
            verificacion.ReglasEvaluadas
                .Select(r => r.ADto())
                .ToArray());
    }

    public static PostulacionResumenDto AResumenDto(this Postulacion postulacion)
    {
        ArgumentNullException.ThrowIfNull(postulacion);

        return new PostulacionResumenDto(
            postulacion.Id,
            postulacion.CodigoPostulacion,
            postulacion.BorradorPostulacionId,
            postulacion.PostulanteId,
            postulacion.ConvocatoriaId,
            postulacion.ProgramaBecaId,
            postulacion.PeriodoAcademicoId,
            postulacion.Estado.ACodigo(),
            postulacion.FechaEnvio,
            postulacion.Documentos.Count);
    }

    public static ResumenPrevioEnvioBorradorDto AResumenPrevioEnvioDto(
        BorradorPostulacion borrador,
        Postulante postulante,
        ConvocatoriaInformacion convocatoria)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(postulante);
        ArgumentNullException.ThrowIfNull(convocatoria);

        var requisitos = convocatoria.DocumentosRequeridos;
        var faltantes = Postulacion.ObtenerDocumentosObligatoriosFaltantes(borrador, requisitos);
        var idsCargados = borrador.Documentos.Select(d => d.DocumentoRequeridoId).ToHashSet();
        var totalObligatorios = requisitos.Count(r => r.Obligatorio);
        var obligatoriosCargados = requisitos.Count(r => r.Obligatorio && idsCargados.Contains(r.Id));

        var puedeEnviar = borrador.EstaEnProgreso()
            && postulante.EstadoPerfil == EstadoPerfil.Completo
            && faltantes.Count == 0;

        return new ResumenPrevioEnvioBorradorDto(
            borrador.Id,
            convocatoria.Id,
            convocatoria.Codigo,
            convocatoria.Nombre,
            convocatoria.FechaCierre,
            borrador.Estado.ACodigo(),
            new DatosClavePostulanteResumenDto(
                postulante.Id,
                postulante.NumeroDocumentoIdentidad,
                postulante.Nombres,
                postulante.Apellidos,
                postulante.DatosContacto.CorreoElectronico,
                postulante.EstadoPerfil.ACodigo()),
            requisitos.Select(d => new DocumentoRequeridoConvocatoriaDto(
                d.Id,
                d.TipoDocumento,
                d.Nombre,
                d.Descripcion,
                d.Obligatorio,
                d.TiposMimePermitidos,
                d.TamanioMaximoMb)).ToArray(),
            borrador.Documentos
                .OrderBy(d => d.FechaCarga)
                .Select(d => d.ADto())
                .ToArray(),
            faltantes
                .Select(f => new DocumentoFaltanteObligatorioDto(f.Id, f.TipoDocumento, f.Nombre))
                .ToArray(),
            obligatoriosCargados,
            totalObligatorios,
            puedeEnviar);
    }
}
