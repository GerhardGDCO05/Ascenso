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
        DateTimeOffset? ahoraUtc = null,
        DatosClavePostulanteResumenDto? postulante = null)
    {
        ArgumentNullException.ThrowIfNull(postulacion);

        var puedeRetirar = postulacion.Estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion;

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
            postulacion.UltimaVerificacionElegibilidad?.ADto(postulacion),
            postulacion.HistorialEstados
                .OrderBy(h => h.FechaCambio)
                .Select(h => h.ADto())
                .ToArray(),
            puedeRetirar,
            postulacion.Version,
            postulante);
    }

    public static DatosClavePostulanteResumenDto ADatosClaveResumenDto(this Postulante postulante)
    {
        ArgumentNullException.ThrowIfNull(postulante);

        return new DatosClavePostulanteResumenDto(
            postulante.Id,
            postulante.NumeroDocumentoIdentidad,
            postulante.Nombres,
            postulante.Apellidos,
            postulante.DatosContacto.CorreoElectronico,
            postulante.EstadoPerfil.ACodigo());
    }

    public static PostulacionEquipoResumenDto AEquipoResumenDto(
        this ItemPostulacionEquipo item,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(item);

        var postulacion = item.Postulacion;
        var documentos = postulacion.Documentos;

        var totalDocumentos = documentos.Count;
        var documentosAprobados = documentos.Count(d => d.Estado == EstadoDocumentoPostulacion.Aprobado);
        var documentosRechazados = documentos.Count(d => d.Estado == EstadoDocumentoPostulacion.Rechazado);
        var documentosPlazoVencido = documentos.Count(d =>
            (d.Estado == EstadoDocumentoPostulacion.NoSubsanado && d.Congelado)
            || d.TienePlazoVencidoEn(ahoraUtc));
        var documentosConProrrogaActiva = documentos.Count(d =>
            d.Estado == EstadoDocumentoPostulacion.NoSubsanado
            && !d.Congelado
            && !d.TienePlazoVencidoEn(ahoraUtc));
        var documentosPendientes = documentos.Count(d =>
            d.Estado is EstadoDocumentoPostulacion.Cargado
                or EstadoDocumentoPostulacion.EnRevision
                or EstadoDocumentoPostulacion.Corregido);
        var requiereSubsanacion = documentosRechazados > 0
            || documentosPlazoVencido > 0
            || documentosConProrrogaActiva > 0;
        var nombreCompleto = $"{item.NombresPostulante} {item.ApellidosPostulante}".Trim();

        return new PostulacionEquipoResumenDto(
            postulacion.Id,
            postulacion.CodigoPostulacion,
            postulacion.PostulanteId,
            nombreCompleto,
            item.DocumentoIdentidadPostulante,
            item.CorreoPostulante,
            postulacion.ConvocatoriaId,
            postulacion.ProgramaBecaId,
            postulacion.PeriodoAcademicoId,
            postulacion.Estado.ACodigo(),
            postulacion.FechaEnvio,
            totalDocumentos,
            documentosAprobados,
            documentosPendientes,
            documentosRechazados,
            documentosPlazoVencido,
            requiereSubsanacion,
            postulacion.Version);
    }

    public static HistorialEstadoPostulacionDto ADto(this HistorialEstadoPostulacion historial)
    {
        ArgumentNullException.ThrowIfNull(historial);

        var motivo = historial.Motivo.StartsWith(
            "Otorgamiento confirmado por MS-BEC [Idempotency-Key: ",
            StringComparison.Ordinal)
            ? "Otorgamiento de beca confirmado."
            : historial.Motivo;

        return new HistorialEstadoPostulacionDto(
            historial.Id,
            historial.EstadoAnterior.ACodigo(),
            historial.EstadoNuevo.ACodigo(),
            motivo,
            historial.UsuarioAutorId,
            historial.FechaCambio);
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

    public static VerificacionElegibilidadDto ADto(
        this VerificacionElegibilidad verificacion,
        Postulacion postulacion,
        bool puedeAnularElegibilidad = false)
    {
        ArgumentNullException.ThrowIfNull(verificacion);
        ArgumentNullException.ThrowIfNull(postulacion);

        var reglasEvaluadas = verificacion.ReglasEvaluadas
            .Select(r => r.ADto())
            .ToArray();

        var reglasIncumplidas = verificacion.EsElegible
            ? Array.Empty<DetalleReglaEvaluadaDto>()
            : verificacion.ReglasEvaluadas
                .Where(r => r.EsExcluyente && !r.Cumple)
                .Select(r => r.ADto())
                .ToArray();

        var puedeConsultarFundacion = postulacion.Estado == EstadoPostulacion.NoElegible
            && postulacion.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad;

        var urlCanalConsultas = puedeConsultarFundacion
            ? $"/postulaciones/{postulacion.Id}/consultas"
            : null;

        var mensajeEstadoPostulante = ResolverMensajeEstadoPostulante(postulacion, verificacion);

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
            reglasEvaluadas,
            postulacion.Estado.ACodigo(),
            postulacion.CausaNoElegibilidad?.ACodigo(),
            reglasIncumplidas,
            mensajeEstadoPostulante,
            puedeConsultarFundacion,
            urlCanalConsultas,
            puedeAnularElegibilidad);
    }

    private static string ResolverMensajeEstadoPostulante(
        Postulacion postulacion,
        VerificacionElegibilidad verificacion)
    {
        if (postulacion.Estado == EstadoPostulacion.NoElegible
            && postulacion.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad)
        {
            return "Tu postulación fue dictaminada como No elegible por incumplimiento de uno o más requisitos básicos de la convocatoria. Revisa el detalle de reglas incumplidas o contacta a la Fundación si consideras que existe un error o caso límite.";
        }

        if (postulacion.Estado == EstadoPostulacion.EnVerificacion && verificacion.AnuladaPorCoordinador)
        {
            return "El dictamen previo de no elegibilidad fue anulado por el coordinador del programa. Tu postulación se encuentra en verificación.";
        }

        return postulacion.Estado switch
        {
            EstadoPostulacion.EnVerificacion => "Tu postulación superó la verificación automática de requisitos básicos y se encuentra pendiente de revisión documental.",
            EstadoPostulacion.EnEvaluacion => "Tu postulación superó la verificación automática de elegibilidad y avanzó a la etapa de evaluación.",
            _ => "El resultado de verificación automática de tu postulación fue registrado."
        };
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
            postulacion.Documentos.Count,
            postulacion.Version);
    }

    public static ResumenPrevioEnvioBorradorDto AResumenPrevioEnvioDto(
        BorradorPostulacion borrador,
        Postulante postulante,
        ConvocatoriaInformacion convocatoria,
        DateTimeOffset? ahoraUtc = null)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(postulante);
        ArgumentNullException.ThrowIfNull(convocatoria);

        var requisitos = convocatoria.DocumentosRequeridos;
        var faltantes = Postulacion.ObtenerDocumentosObligatoriosFaltantes(borrador, requisitos);
        var idsCargados = borrador.Documentos.Select(d => d.DocumentoRequeridoId).ToHashSet();
        var totalObligatorios = requisitos.Count(r => r.Obligatorio);
        var obligatoriosCargados = requisitos.Count(r => r.Obligatorio && idsCargados.Contains(r.Id));

        var convocatoriaAbierta = !ahoraUtc.HasValue || convocatoria.EstaAbiertaEn(ahoraUtc.Value);

        var puedeEnviar = borrador.EstaEnProgreso()
            && convocatoriaAbierta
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
