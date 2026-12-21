using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Historial.Agregados;

/// <summary>
/// Hecho del historial longitudinal de un becario (RF-28), proyectado desde el
/// evento <c>HechoHistorialBecario</c> de MS-BEC. Es append-only: un hecho no se
/// corrige ni se borra, los cambios posteriores llegan como hechos nuevos.
/// </summary>
public sealed class EventoHistorialBecario : EntidadInmutable
{
    public const int LongitudMaximaCodigo = 60;
    public const int LongitudMaximaMotivo = 200;

    // Constructor requerido por EF Core.
    private EventoHistorialBecario()
    {
        TipoEntidad = string.Empty;
        EstadoNuevo = string.Empty;
        MotivoJustificado = string.Empty;
    }

    private EventoHistorialBecario(
        Guid id,
        DateTimeOffset fechaRecepcion,
        Guid usuarioAutorId,
        Guid correlacionId,
        Guid eventoOrigenId,
        Guid historialId,
        DateTimeOffset fechaHecho,
        Guid postulanteEstudianteId,
        Guid cadenaBecaId,
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string tipoEntidad,
        Guid entidadReferenciaId,
        string? estadoAnterior,
        string estadoNuevo,
        string motivoJustificado,
        bool tieneJustificacionDetallada,
        Guid? autorizacionOtpId,
        bool estadoTerminalIrreversible)
        : base(id, fechaRecepcion, usuarioAutorId, correlacionId)
    {
        EventoOrigenId = eventoOrigenId;
        HistorialId = historialId;
        FechaHecho = fechaHecho;
        PostulanteEstudianteId = postulanteEstudianteId;
        CadenaBecaId = cadenaBecaId;
        BecaId = becaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        TipoEntidad = tipoEntidad;
        EntidadReferenciaId = entidadReferenciaId;
        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        MotivoJustificado = motivoJustificado;
        TieneJustificacionDetallada = tieneJustificacionDetallada;
        AutorizacionOtpId = autorizacionOtpId;
        EstadoTerminalIrreversible = estadoTerminalIrreversible;
    }

    /// <summary>Identificador del evento de integración (clave de idempotencia).</summary>
    public Guid EventoOrigenId { get; }

    public Guid HistorialId { get; }

    /// <summary>Momento en que ocurrió el hecho en MS-BEC (UTC, precisión de microsegundos).</summary>
    public DateTimeOffset FechaHecho { get; }

    public Guid PostulanteEstudianteId { get; }

    public Guid CadenaBecaId { get; }

    public Guid BecaId { get; }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }

    /// <summary>Código de la entidad de MS-BEC (por ejemplo <c>BECA</c> u <c>OFERTA_BECA</c>).</summary>
    public string TipoEntidad { get; }

    public Guid EntidadReferenciaId { get; }

    public string? EstadoAnterior { get; }

    public string EstadoNuevo { get; }

    /// <summary>Etiqueta controlada del motivo; el texto libre queda en MS-BEC.</summary>
    public string MotivoJustificado { get; }

    public bool TieneJustificacionDetallada { get; }

    public Guid? AutorizacionOtpId { get; }

    public bool EstadoTerminalIrreversible { get; }

    /// <summary>
    /// Crea el hecho validando los identificadores y códigos obligatorios del contrato.
    /// </summary>
    public static EventoHistorialBecario Registrar(
        Guid eventoOrigenId,
        Guid correlacionId,
        DateTimeOffset fechaHecho,
        Guid historialId,
        Guid postulanteEstudianteId,
        Guid cadenaBecaId,
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string tipoEntidad,
        Guid entidadReferenciaId,
        string? estadoAnterior,
        string estadoNuevo,
        Guid usuarioAutorId,
        string motivoJustificado,
        bool tieneJustificacionDetallada,
        Guid? autorizacionOtpId,
        bool estadoTerminalIrreversible,
        DateTimeOffset fechaRecepcion)
    {
        ExigirId(eventoOrigenId, "eventId");
        ExigirId(historialId, "historialId");
        ExigirId(postulanteEstudianteId, "postulanteEstudianteId");
        ExigirId(cadenaBecaId, "cadenaBecaId");
        ExigirId(becaId, "becaId");
        ExigirId(programaBecaId, "programaBecaId");
        ExigirId(periodoAcademicoId, "periodoAcademicoId");
        ExigirId(entidadReferenciaId, "entidadReferenciaId");
        ExigirId(usuarioAutorId, "usuarioAutorId");

        if (fechaHecho == default)
        {
            throw new HechoHistorialInvalidoException("occurredAt", "es obligatorio");
        }

        if (fechaRecepcion == default)
        {
            throw new HechoHistorialInvalidoException("fechaRecepcion", "es obligatoria");
        }

        if (autorizacionOtpId == Guid.Empty)
        {
            throw new HechoHistorialInvalidoException("autorizacionOtpId", "no puede ser un identificador vacío");
        }

        var tipo = NormalizarCodigo(tipoEntidad, "tipoEntidad", LongitudMaximaCodigo)!;
        var nuevo = NormalizarCodigo(estadoNuevo, "estadoNuevo", LongitudMaximaCodigo)!;
        var anterior = string.IsNullOrWhiteSpace(estadoAnterior)
            ? null
            : NormalizarCodigo(estadoAnterior, "estadoAnterior", LongitudMaximaCodigo);
        var motivo = NormalizarCodigo(motivoJustificado, "motivoJustificado", LongitudMaximaMotivo)!;

        var recepcion = TruncarAMicrosegundos(fechaRecepcion.ToUniversalTime());

        return new EventoHistorialBecario(
            UuidV7.Nuevo(recepcion),
            recepcion,
            usuarioAutorId,
            correlacionId == Guid.Empty ? eventoOrigenId : correlacionId,
            eventoOrigenId,
            historialId,
            TruncarAMicrosegundos(fechaHecho.ToUniversalTime()),
            postulanteEstudianteId,
            cadenaBecaId,
            becaId,
            programaBecaId,
            periodoAcademicoId,
            tipo,
            entidadReferenciaId,
            anterior,
            nuevo,
            motivo,
            tieneJustificacionDetallada,
            autorizacionOtpId,
            estadoTerminalIrreversible);
    }

    private static void ExigirId(Guid valor, string campo)
    {
        if (valor == Guid.Empty)
        {
            throw new HechoHistorialInvalidoException(campo, "es obligatorio");
        }
    }

    private static string? NormalizarCodigo(string? valor, string campo, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new HechoHistorialInvalidoException(campo, "es obligatorio");
        }

        var normalizado = valor.Trim();
        if (normalizado.Length > longitudMaxima)
        {
            throw new HechoHistorialInvalidoException(campo, $"excede {longitudMaxima} caracteres");
        }

        return normalizado;
    }

    private static DateTimeOffset TruncarAMicrosegundos(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
