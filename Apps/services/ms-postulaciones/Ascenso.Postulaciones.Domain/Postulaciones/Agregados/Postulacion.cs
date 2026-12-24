using System.Globalization;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Politicas;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Agregados;

/// <summary>
/// Agregado raíz que representa una postulación formal enviada por un postulante
/// a una convocatoria, con sus documentos congelados y ciclo de verificación documental.
/// </summary>
public sealed class Postulacion : AggregateRoot
{
    public const int LongitudMinimaJustificacionReapertura = 10;
    public const int LongitudMaximaMotivoRetiro = 500;
    public const int LongitudMaximaClaveIdempotencia = 128;

    private const string PrefijoMotivoOtorgamiento = "Otorgamiento confirmado por MS-BEC [Idempotency-Key: ";
    private const string SufijoMotivoOtorgamiento = "]";

    private static readonly TimeSpan _desfaseUtcMenosCuatro = TimeSpan.FromHours(-4);
    private readonly List<DocumentoPostulacion> _documentos = [];
    private readonly List<VerificacionElegibilidad> _verificacionesElegibilidad = [];
    private readonly List<HistorialEstadoPostulacion> _historialEstados = [];

    private Postulacion()
    {
    }

    private Postulacion(
        Guid id,
        string codigoPostulacion,
        Guid borradorPostulacionId,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaEnvioUtc,
        Guid usuarioCreacionId)
        : base(id, fechaEnvioUtc, usuarioCreacionId)
    {
        CodigoPostulacion = codigoPostulacion;
        BorradorPostulacionId = borradorPostulacionId;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Estado = EstadoPostulacion.Recibida;
        EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Pendiente;
        FechaEnvio = fechaEnvioUtc;
    }

    public string CodigoPostulacion { get; private set; } = string.Empty;

    public Guid BorradorPostulacionId { get; private set; }

    public Guid PostulanteId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public EstadoPostulacion Estado { get; private set; }

    public EstadoElegibilidadAutomatica EstadoElegibilidadAutomatica { get; private set; }

    public CausaNoElegibilidad? CausaNoElegibilidad { get; private set; }

    public string? JustificacionUltimaReapertura { get; private set; }

    public DateTimeOffset? FechaUltimaReapertura { get; private set; }

    public DateTimeOffset FechaEnvio { get; private set; }

    public IReadOnlyCollection<DocumentoPostulacion> Documentos => _documentos.AsReadOnly();

    public IReadOnlyCollection<VerificacionElegibilidad> VerificacionesElegibilidad => _verificacionesElegibilidad.AsReadOnly();

    public IReadOnlyCollection<HistorialEstadoPostulacion> HistorialEstados => _historialEstados.AsReadOnly();

    public VerificacionElegibilidad? UltimaVerificacionElegibilidad
        => _verificacionesElegibilidad
            .OrderByDescending(v => v.FechaCreacion)
            .FirstOrDefault();

    public static Postulacion CrearDesdeBorrador(
        BorradorPostulacion borrador,
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> documentosRequeridos,
        Guid usuarioId,
        DateTimeOffset fechaEnvio)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(documentosRequeridos);

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        borrador.AsegurarEnProgreso();

        var faltantes = ObtenerDocumentosObligatoriosFaltantes(borrador, documentosRequeridos);
        if (faltantes.Count > 0)
        {
            throw new DocumentosObligatoriosIncompletosException(
                faltantes.Select(d => d.Nombre).ToArray());
        }

        var fechaUtc = fechaEnvio.ToUniversalTime();
        var postulacionId = UuidV7.Nuevo(fechaUtc);
        var codigo = GenerarCodigoPostulacion(postulacionId, fechaUtc);

        var postulacion = new Postulacion(
            postulacionId,
            codigo,
            borrador.Id,
            borrador.PostulanteId,
            borrador.ConvocatoriaId,
            borrador.ProgramaBecaId,
            borrador.PeriodoAcademicoId,
            fechaUtc,
            usuarioId);

        foreach (var soporte in borrador.Documentos)
        {
            postulacion._documentos.Add(
                DocumentoPostulacion.CongelarDesdeBorrador(
                    postulacionId,
                    soporte,
                    usuarioId,
                    fechaUtc));
        }

        postulacion.RegistrarEventoDominio(
            new PostulacionRecibidaEvento(
                postulacion.Id,
                postulacion.CodigoPostulacion,
                postulacion.PostulanteId,
                postulacion.ConvocatoriaId,
                postulacion.ProgramaBecaId,
                postulacion.PeriodoAcademicoId,
                fechaUtc));

        return postulacion;
    }

    public static IReadOnlyList<DocumentoRequeridoConvocatoria> ObtenerDocumentosObligatoriosFaltantes(
        BorradorPostulacion borrador,
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> documentosRequeridos)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(documentosRequeridos);

        var cargados = borrador.Documentos
            .Select(d => d.DocumentoRequeridoId)
            .ToHashSet();

        return documentosRequeridos
            .Where(r => r.Obligatorio && !cargados.Contains(r.Id))
            .OrderBy(r => r.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Habilita la postulación en <see cref="EstadoPostulacion.EnVerificacion"/> tras superarse o anularse
    /// la verificación automática de elegibilidad (RF-04 / DEC-09).
    /// </summary>
    public void HabilitarVerificacionDocumental(
        EstadoElegibilidadAutomatica estadoElegibilidad,
        Guid usuarioId,
        DateTimeOffset ahora)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (Estado is not (EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion))
        {
            throw new PostulacionNoEnVerificacionException(
                "Solo una postulación recibida o en verificación puede actualizar su compuerta de elegibilidad.");
        }

        var ahoraUtc = ahora.ToUniversalTime();
        EstadoElegibilidadAutomatica = estadoElegibilidad;

        EstadoPostulacion estadoDestino;
        string motivo;
        if (estadoElegibilidad == EstadoElegibilidadAutomatica.Rechazada)
        {
            estadoDestino = EstadoPostulacion.NoElegible;
            CausaNoElegibilidad = Enums.CausaNoElegibilidad.ReglaElegibilidad;
            motivo = "Compuerta de elegibilidad rechazada; postulación marcada como No elegible.";
        }
        else
        {
            estadoDestino = EstadoPostulacion.EnVerificacion;
            CausaNoElegibilidad = null;
            motivo = "Compuerta de elegibilidad habilitada; expediente listo para revisión documental.";
        }

        if (Estado != estadoDestino)
        {
            TransicionarEstado(estadoDestino, motivo, usuarioId, ahoraUtc);
        }

        ActualizarAuditoria(usuarioId, ahoraUtc);
    }

    /// <summary>
    /// Ejecuta la transición síncrona RECIBIDA → EN_VERIFICACION y aplica el dictamen
    /// inmutable emitido por <see cref="Servicios.MotorElegibilidadBasica"/> (RF-04 / DEC-02 / DEC-09).
    /// </summary>
    public VerificacionElegibilidad AplicarVerificacionElegibilidad(
        VerificacionElegibilidad verificacion,
        bool requiereRevisionDocumentalPrevia,
        Guid usuarioSistemaId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(verificacion);

        if (usuarioSistemaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario del sistema es obligatorio.", nameof(usuarioSistemaId));
        }

        if (Estado != EstadoPostulacion.Recibida)
        {
            throw new PostulacionNoEnVerificacionException(
                "La verificación automática inicial solo puede aplicarse sobre una postulación en estado RECIBIDA.");
        }

        if (verificacion.PostulacionId != Id)
        {
            throw new ArgumentException(
                "La verificación de elegibilidad no corresponde a esta postulación.",
                nameof(verificacion));
        }

        var ahoraUtc = ahora.ToUniversalTime();
        _verificacionesElegibilidad.Add(verificacion);

        if (!verificacion.EsElegible)
        {
            EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Rechazada;
            CausaNoElegibilidad = Enums.CausaNoElegibilidad.ReglaElegibilidad;
            TransicionarEstado(
                EstadoPostulacion.NoElegible,
                "Verificación automática de elegibilidad no superada por incumplimiento de requisitos básicos.",
                usuarioSistemaId,
                ahoraUtc);
            ActualizarAuditoria(usuarioSistemaId, ahoraUtc);

            var codigosIncumplidos = verificacion.ReglasEvaluadas
                .Where(r => r.EsExcluyente && !r.Cumple)
                .Select(r => r.Codigo)
                .ToArray();

            RegistrarEventoDominio(
                new PostulacionDictaminadaNoElegibleEvento(
                    Id,
                    CodigoPostulacion,
                    PostulanteId,
                    ConvocatoriaId,
                    Enums.CausaNoElegibilidad.ReglaElegibilidad,
                    codigosIncumplidos,
                    "Tu postulación fue dictaminada como No elegible por incumplimiento de requisitos básicos de la convocatoria. Ingresa al portal para ver el detalle completo o comunicarte con la Fundación.",
                    $"/postulaciones/{Id}/verificacion-elegibilidad",
                    permiteConsultaMensajeria: true,
                    Version,
                    ahoraUtc));

            return verificacion;
        }

        if (requiereRevisionDocumentalPrevia)
        {
            EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Aprobada;
            CausaNoElegibilidad = null;
            TransicionarEstado(
                EstadoPostulacion.EnVerificacion,
                "Verificación automática de elegibilidad superada; expediente listo para revisión documental.",
                usuarioSistemaId,
                ahoraUtc);
        }
        else
        {
            EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Aprobada;
            CausaNoElegibilidad = null;
            TransicionarEstado(
                EstadoPostulacion.EnEvaluacion,
                "Verificación automática de elegibilidad superada en convocatoria sin revisión documental previa.",
                usuarioSistemaId,
                ahoraUtc);
        }

        ActualizarAuditoria(usuarioSistemaId, ahoraUtc);
        return verificacion;
    }

    /// <summary>
    /// Anula excepcionalmente un dictamen automático de no elegibilidad (RF-04 / DEC-09 / HU 4.3),
    /// devolviendo la postulación a EN_VERIFICACION sin re-ejecutar el motor automático y
    /// registrando la transición inmutable en <see cref="HistorialEstados"/>.
    /// </summary>
    public VerificacionElegibilidad AnularElegibilidad(
        string justificacion,
        bool requiereRevisionDocumentalPrevia,
        Guid actorId,
        DateTimeOffset ahora)
    {
        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        if (Estado != EstadoPostulacion.NoElegible
            || CausaNoElegibilidad != Enums.CausaNoElegibilidad.ReglaElegibilidad)
        {
            throw new TransicionPostulacionInvalidaException(
                "Solo es posible anular la elegibilidad de postulaciones en estado NO_ELEGIBLE por causa REGLA_ELEGIBILIDAD.");
        }

        var verificacion = UltimaVerificacionElegibilidad;
        if (verificacion is null || verificacion.AnuladaPorCoordinador)
        {
            throw new TransicionPostulacionInvalidaException(
                "No existe un dictamen de no elegibilidad vigente susceptible de anulación.");
        }

        var ahoraUtc = ahora.ToUniversalTime();
        verificacion.AnularPorCoordinador(actorId, justificacion, ahoraUtc);

        var justificacionLimpia = verificacion.JustificacionAnulacion!;

        EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.AnuladaPorExcepcion;
        CausaNoElegibilidad = null;
        TransicionarEstado(
            EstadoPostulacion.EnVerificacion,
            justificacionLimpia,
            actorId,
            ahoraUtc);

        if (!requiereRevisionDocumentalPrevia)
        {
            TransicionarEstado(
                EstadoPostulacion.EnEvaluacion,
                "Elegibilidad anulada por excepción en convocatoria sin revisión documental previa.",
                actorId,
                ahoraUtc.AddMilliseconds(1));
        }

        ActualizarAuditoria(actorId, ahoraUtc);

        RegistrarEventoDominio(
            new ElegibilidadAnuladaPorExcepcionEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                verificacion.Id,
                actorId,
                justificacionLimpia,
                Estado,
                $"/postulaciones/{Id}/verificacion-elegibilidad",
                Version,
                ahoraUtc));

        return verificacion;
    }

    /// <summary>
    /// Cancela oficialmente la participación del postulante antes de iniciar evaluación (RF-05 / Tabla 3.1),
    /// transicionando la postulación al estado terminal <see cref="EstadoPostulacion.Retirada"/> sin eliminar
    /// documentos ni dictámenes históricos.
    /// </summary>
    public void RetirarVoluntariamente(
        Guid usuarioPostulanteId,
        DateTimeOffset ahora,
        string? motivoOpcional = null)
    {
        if (usuarioPostulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioPostulanteId));
        }

        if (Estado is not (EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion))
        {
            throw new TransicionPostulacionInvalidaException(
                "Solo es posible retirar voluntariamente una postulación en estado RECIBIDA o EN_VERIFICACION.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivoOpcional)
            ? null
            : motivoOpcional.Trim();

        if (motivoLimpio is not null && motivoLimpio.Length > LongitudMaximaMotivoRetiro)
        {
            throw new ArgumentException(
                $"El motivo opcional de retiro no puede superar los {LongitudMaximaMotivoRetiro} caracteres.",
                nameof(motivoOpcional));
        }

        var estadoAnterior = Estado;
        var ahoraUtc = ahora.ToUniversalTime();
        var motivoRegistrado = motivoLimpio ?? "Retiro voluntario confirmado por el postulante.";

        TransicionarEstado(
            EstadoPostulacion.Retirada,
            motivoRegistrado,
            usuarioPostulanteId,
            ahoraUtc);

        ActualizarAuditoria(usuarioPostulanteId, ahoraUtc);

        RegistrarEventoDominio(
            new PostulacionRetiradaVoluntariamenteEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                estadoAnterior,
                Version,
                ahoraUtc));
    }

    /// <summary>
    /// Transiciona la postulación desde <see cref="EstadoPostulacion.EnEvaluacion"/> al estado
    /// terminal <see cref="EstadoPostulacion.Otorgada"/> al confirmarse la emisión de una oferta
    /// en <c>MS-BEC</c> (RF-15 / Tabla 3.1). Retorna <c>true</c> si aplicó la transición o
    /// <c>false</c> si ya estaba otorgada con exactamente la misma clave de idempotencia.
    /// </summary>
    public bool Otorgar(
        Guid usuarioActorId,
        Guid correlacionId,
        string claveIdempotencia,
        DateTimeOffset fechaActual)
    {
        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        if (correlacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de correlación es obligatorio.", nameof(correlacionId));
        }

        if (fechaActual == default)
        {
            throw new ArgumentException("La fecha actual de operación es obligatoria.", nameof(fechaActual));
        }

        var claveNormalizada = claveIdempotencia?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(claveNormalizada)
            || claveNormalizada.Length > LongitudMaximaClaveIdempotencia)
        {
            throw new ArgumentException(
                $"La clave de idempotencia es obligatoria y no puede superar los {LongitudMaximaClaveIdempotencia} caracteres.",
                nameof(claveIdempotencia));
        }

        var motivoEsperado = FormatearMotivoOtorgamiento(claveNormalizada);

        if (Estado == EstadoPostulacion.Otorgada)
        {
            var coincideClave = _historialEstados.Any(h =>
                h.EstadoNuevo == EstadoPostulacion.Otorgada
                && string.Equals(h.Motivo, motivoEsperado, StringComparison.Ordinal));

            if (coincideClave)
            {
                return false;
            }

            throw new PostulacionYaOtorgadaException();
        }

        if (Estado != EstadoPostulacion.EnEvaluacion)
        {
            throw new TransicionPostulacionInvalidaException(
                "Solo es posible otorgar una postulación que se encuentre en estado EN_EVALUACION.");
        }

        var fechaUtc = fechaActual.ToUniversalTime();
        TransicionarEstado(
            EstadoPostulacion.Otorgada,
            motivoEsperado,
            usuarioActorId,
            fechaUtc,
            correlacionId);

        ActualizarAuditoria(usuarioActorId, fechaUtc);

        RegistrarEventoDominio(
            new PostulacionOtorgadaEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                ProgramaBecaId,
                PeriodoAcademicoId,
                usuarioActorId,
                correlacionId,
                claveNormalizada,
                Version,
                fechaUtc));

        return true;
    }

    public DocumentoPostulacion AprobarDocumento(
        Guid documentoRequeridoId,
        Guid coordinadorId,
        IReadOnlyCollection<Guid> documentosObligatoriosIds,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(documentosObligatoriosIds);

        if (coordinadorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del coordinador es obligatorio.", nameof(coordinadorId));
        }

        AsegurarCompuertaRevisionDocumental();

        var documento = ObtenerDocumentoRequerido(documentoRequeridoId);
        var ahoraUtc = ahora.ToUniversalTime();
        documento.Aprobar(coordinadorId, ahoraUtc);

        var todosObligatoriosAprobados = documentosObligatoriosIds.All(reqId =>
            _documentos.Any(d =>
                d.DocumentoRequeridoId == reqId
                && d.Estado == EstadoDocumentoPostulacion.Aprobado));

        if (todosObligatoriosAprobados && Estado != EstadoPostulacion.EnEvaluacion)
        {
            TransicionarEstado(
                EstadoPostulacion.EnEvaluacion,
                "Todos los documentos obligatorios fueron aprobados; expediente habilitado para evaluación.",
                coordinadorId,
                ahoraUtc);
        }

        ActualizarAuditoria(coordinadorId, ahoraUtc);
        return documento;
    }

    public DocumentoPostulacion RechazarDocumento(
        Guid documentoRequeridoId,
        string motivoRechazo,
        DateTimeOffset fechaLimiteCorreccion,
        Guid coordinadorId,
        DateTimeOffset ahora)
    {
        if (coordinadorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del coordinador es obligatorio.", nameof(coordinadorId));
        }

        AsegurarCompuertaRevisionDocumental();

        var documento = ObtenerDocumentoRequerido(documentoRequeridoId);
        var ahoraUtc = ahora.ToUniversalTime();
        documento.Rechazar(motivoRechazo, fechaLimiteCorreccion, coordinadorId, ahoraUtc);
        ActualizarAuditoria(coordinadorId, ahoraUtc);

        RegistrarEventoDominio(
            new DocumentoPostulacionRechazadoEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                documento.Id,
                documento.DocumentoRequeridoId,
                documento.MotivoRechazo!,
                documento.FechaLimiteCorreccion!.Value,
                coordinadorId,
                ahoraUtc));

        return documento;
    }

    public DocumentoPostulacion SubsanarDocumento(
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        Guid usuarioId,
        DateTimeOffset ahora)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (Estado != EstadoPostulacion.EnVerificacion)
        {
            throw new PostulacionNoEnVerificacionException(
                "Solo es posible subsanar documentos mientras la postulación se encuentre en estado EN_VERIFICACION.");
        }

        var documento = ObtenerDocumentoRequerido(documentoRequeridoId);
        var ahoraUtc = ahora.ToUniversalTime();
        documento.Subsanar(
            nombreArchivoOriginal,
            tipoMime,
            tamanioBytes,
            rutaAlmacenamiento,
            hashSha256,
            usuarioId,
            ahoraUtc);

        ActualizarAuditoria(usuarioId, ahoraUtc);

        RegistrarEventoDominio(
            new DocumentoPostulacionSubsanadoEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                documento.Id,
                documento.DocumentoRequeridoId,
                documento.VersionActual,
                documento.HashSha256,
                usuarioId,
                ahoraUtc));

        return documento;
    }

    public bool VencerSubsanacion(DateTimeOffset ahora, Guid usuarioSistemaId)
    {
        if (usuarioSistemaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario del sistema es obligatorio.", nameof(usuarioSistemaId));
        }

        if (Estado != EstadoPostulacion.EnVerificacion)
        {
            return false;
        }

        var ahoraUtc = ahora.ToUniversalTime();
        var vencidos = _documentos.Where(d => d.TienePlazoVencidoEn(ahoraUtc)).ToArray();
        if (vencidos.Length == 0)
        {
            return false;
        }

        foreach (var documento in vencidos)
        {
            documento.MarcarNoSubsanado(usuarioSistemaId, ahoraUtc);
        }

        CausaNoElegibilidad = Enums.CausaNoElegibilidad.DocumentacionNoSubsanada;
        TransicionarEstado(
            EstadoPostulacion.NoElegible,
            "Plazo de subsanación documental vencido sin recibir corrección.",
            usuarioSistemaId,
            ahoraUtc);
        ActualizarAuditoria(usuarioSistemaId, ahoraUtc);

        return true;
    }

    public IReadOnlyList<Guid> ReabrirSubsanacionDocumental(
        string justificacion,
        DateTimeOffset nuevaFechaLimiteCorreccion,
        Guid coordinadorId,
        DateTimeOffset ahora)
    {
        if (coordinadorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del coordinador es obligatorio.", nameof(coordinadorId));
        }

        if (Estado != EstadoPostulacion.NoElegible
            || CausaNoElegibilidad != Enums.CausaNoElegibilidad.DocumentacionNoSubsanada)
        {
            throw new ReaperturaSubsanacionInvalidaException(
                "Solo se puede reabrir la subsanación documental en postulaciones en estado NO_ELEGIBLE por causa DOCUMENTACION_NO_SUBSANADA.",
                estadoHttp: 409);
        }

        var justificacionLimpia = justificacion?.Trim() ?? string.Empty;
        if (justificacionLimpia.Length < LongitudMinimaJustificacionReapertura)
        {
            throw new ReaperturaSubsanacionInvalidaException(
                $"La justificación de reapertura debe tener al menos {LongitudMinimaJustificacionReapertura} caracteres.",
                estadoHttp: 422);
        }

        var ahoraUtc = ahora.ToUniversalTime();
        var nuevaFechaUtc = nuevaFechaLimiteCorreccion.ToUniversalTime();
        if (nuevaFechaUtc <= ahoraUtc)
        {
            throw new ReaperturaSubsanacionInvalidaException(
                "La nueva fecha límite de corrección debe ser posterior a la fecha y hora actuales.",
                estadoHttp: 422);
        }

        var documentosNoSubsanados = _documentos
            .Where(d => d.Estado == EstadoDocumentoPostulacion.NoSubsanado)
            .ToArray();

        if (documentosNoSubsanados.Length == 0)
        {
            throw new ReaperturaSubsanacionInvalidaException(
                "No existen documentos en estado NO_SUBSANADO para reabrir en esta postulación.",
                estadoHttp: 409);
        }

        foreach (var documento in documentosNoSubsanados)
        {
            documento.ReabrirParaSubsanacion(nuevaFechaUtc, coordinadorId, ahoraUtc);
        }

        CausaNoElegibilidad = null;
        JustificacionUltimaReapertura = justificacionLimpia;
        FechaUltimaReapertura = ahoraUtc;
        TransicionarEstado(
            EstadoPostulacion.EnVerificacion,
            $"Plazo de subsanación reabierto excepcionalmente: {justificacionLimpia}",
            coordinadorId,
            ahoraUtc);
        ActualizarAuditoria(coordinadorId, ahoraUtc);

        var idsReabiertos = documentosNoSubsanados.Select(d => d.DocumentoRequeridoId).ToArray();

        RegistrarEventoDominio(
            new SubsanacionDocumentalReabiertaEvento(
                Id,
                CodigoPostulacion,
                PostulanteId,
                ConvocatoriaId,
                justificacionLimpia,
                nuevaFechaUtc,
                idsReabiertos,
                coordinadorId,
                ahoraUtc));

        return idsReabiertos;
    }

    private void TransicionarEstado(
        EstadoPostulacion estadoDestino,
        string motivo,
        Guid usuarioActorId,
        DateTimeOffset fechaUtc,
        Guid? correlacionId = null)
    {
        MaquinaEstadosPostulacion.AsegurarTransicionValida(Estado, estadoDestino);

        var estadoAnterior = Estado;
        Estado = estadoDestino;

        _historialEstados.Add(
            HistorialEstadoPostulacion.Crear(
                Id,
                estadoAnterior,
                estadoDestino,
                motivo,
                usuarioActorId,
                fechaUtc,
                correlacionId));

        if (estadoDestino == EstadoPostulacion.EnEvaluacion)
        {
            RegistrarEventoDominio(
                new PostulacionElegibleParaEvaluacionEvento(
                    Id,
                    CodigoPostulacion,
                    PostulanteId,
                    ConvocatoriaId,
                    ProgramaBecaId,
                    PeriodoAcademicoId,
                    fechaUtc));
        }
    }

    private void AsegurarCompuertaRevisionDocumental()
    {
        if (Estado != EstadoPostulacion.EnVerificacion)
        {
            throw new PostulacionNoEnVerificacionException();
        }

        if (EstadoElegibilidadAutomatica is not (
            EstadoElegibilidadAutomatica.Aprobada
            or EstadoElegibilidadAutomatica.AnuladaPorExcepcion))
        {
            throw new ElegibilidadPreviaRequeridaException();
        }
    }

    private DocumentoPostulacion ObtenerDocumentoRequerido(Guid documentoRequeridoId)
        => _documentos.SingleOrDefault(d => d.DocumentoRequeridoId == documentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException(
                "El documento solicitado no existe en la postulación.");

    private static string FormatearMotivoOtorgamiento(string claveNormalizada)
        => $"{PrefijoMotivoOtorgamiento}{claveNormalizada}{SufijoMotivoOtorgamiento}";

    private static string GenerarCodigoPostulacion(Guid postulacionId, DateTimeOffset fechaUtc)
    {
        var anioLocal = fechaUtc.ToOffset(_desfaseUtcMenosCuatro).Year;
        var sufijo = postulacionId.ToString("N", CultureInfo.InvariantCulture)[^8..].ToUpperInvariant();
        return $"POST-{anioLocal.ToString(CultureInfo.InvariantCulture)}-{sufijo}";
    }
}
