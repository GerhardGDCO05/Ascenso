using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Indicadores.Entidades;

/// <summary>
/// Resultado determinista de aplicar un evento sobre <see cref="EstadoBecaIndicador"/>.
/// </summary>
public readonly record struct ResultadoCambioEstadoBeca(
    int DeltaBecasActivadas,
    int DeltaBecariosEnRiesgo,
    bool HuboCambioIndicador);

/// <summary>
/// Estado proyectado por beca para garantizar anti-doble-conteo de activación, exclusión de cierres
/// de oferta sin activación (<c>DEC-03</c>), conservación de riesgo en <c>SUSPENDIDA</c> y manejo
/// determinista de eventos de seguimiento académico fuera de orden (RF-40).
/// </summary>
public sealed class EstadoBecaIndicador
{
    public const int LongitudMaximaEstado = 40;
    public const int LongitudMaximaMotivoRiesgo = 80;

    public const string EstadoOtorgada = "OTORGADA";
    public const string EstadoActiva = "ACTIVA";
    public const string EstadoSuspendida = "SUSPENDIDA";
    public const string EstadoRevocada = "REVOCADA";
    public const string EstadoConcluida = "CONCLUIDA";
    public const string EstadoRenovada = "RENOVADA";
    public const string EstadoBecaFinalizada = "BECA_FINALIZADA";
    public const string EstadoOfertaRechazada = "OFERTA_RECHAZADA";
    public const string EstadoOfertaExpirada = "OFERTA_EXPIRADA";
    public const string EstadoOfertaAnulada = "OFERTA_ANULADA";

    public const string MotivoEntregaTardia = "ENTREGA_TARDIA";
    public const string MotivoNoCumpleCondiciones = "NO_CUMPLE_CONDICIONES";

    // Constructor requerido por EF Core.
    private EstadoBecaIndicador()
    {
        EstadoBeca = string.Empty;
    }

    private EstadoBecaIndicador(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid? postulanteEstudianteId,
        string estadoBeca,
        bool fueActivada,
        DateTimeOffset? fechaUltimoEstadoBecaUtc)
    {
        BecaId = becaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        PostulanteEstudianteId = postulanteEstudianteId;
        EstadoBeca = estadoBeca;
        FueActivada = fueActivada;
        EnRiesgoIncumplimiento = false;
        UltimoMotivoRiesgo = null;
        FechaUltimoEstadoBecaUtc = fechaUltimoEstadoBecaUtc;
        FechaUltimaSenialRiesgoUtc = null;
    }

    public Guid BecaId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public Guid? PostulanteEstudianteId { get; private set; }

    public string EstadoBeca { get; private set; }

    public bool FueActivada { get; private set; }

    public bool EnRiesgoIncumplimiento { get; private set; }

    public string? UltimoMotivoRiesgo { get; private set; }

    public DateTimeOffset? FechaUltimoEstadoBecaUtc { get; private set; }

    public DateTimeOffset? FechaUltimaSenialRiesgoUtc { get; private set; }

    public static EstadoBecaIndicador CrearInicial(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid? postulanteEstudianteId,
        string estadoInicial,
        bool fueActivada,
        DateTimeOffset? fechaUltimoEstadoBecaUtc)
    {
        Exigir(becaId != Guid.Empty, "becaId", "es obligatorio");
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");

        var estado = NormalizarCodigo(estadoInicial, "estadoInicial", LongitudMaximaEstado);
        var postulante = postulanteEstudianteId is { } p && p != Guid.Empty ? p : (Guid?)null;
        var fecha = fechaUltimoEstadoBecaUtc is { } f ? Truncar(f.ToUniversalTime()) : (DateTimeOffset?)null;

        return new EstadoBecaIndicador(
            becaId,
            programaBecaId,
            periodoAcademicoId,
            postulante,
            estado,
            fueActivada,
            fecha);
    }

    /// <summary>
    /// Materializa el contexto de una beca recuperado desde el historial cuando un evento académico
    /// llega antes que el evento de activación en la cola de indicadores. Conserva <c>FueActivada = false</c>
    /// para no perder el conteo único al llegar posteriormente la activación.
    /// </summary>
    public static EstadoBecaIndicador CrearDesdeContextoHistorial(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteEstudianteId)
        => CrearInicial(
            becaId,
            programaBecaId,
            periodoAcademicoId,
            postulanteEstudianteId,
            EstadoActiva,
            fueActivada: false,
            fechaUltimoEstadoBecaUtc: null);

    public static bool EsEstadoTerminal(string estado)
    {
        var normalizado = estado?.Trim().ToUpperInvariant() ?? string.Empty;
        return normalizado is EstadoRevocada
            or EstadoConcluida
            or EstadoRenovada
            or EstadoBecaFinalizada
            or EstadoOfertaRechazada
            or EstadoOfertaExpirada
            or EstadoOfertaAnulada;
    }

    public static string MotivoConsecuencia(string consecuenciaAplicada)
    {
        var normalizada = NormalizarCodigo(consecuenciaAplicada, "consecuenciaAplicada", LongitudMaximaMotivoRiesgo - "CONSECUENCIA_".Length);
        return $"CONSECUENCIA_{normalizada}";
    }

    public ResultadoCambioEstadoBeca AplicarActivacion(Guid? postulanteEstudianteId, DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        EnriquecerPostulante(postulanteEstudianteId);

        var fecha = Truncar(fechaEventoUtc.ToUniversalTime());
        var deltaActivadas = 0;

        if (!FueActivada)
        {
            FueActivada = true;
            deltaActivadas = 1;
        }

        if (FechaUltimoEstadoBecaUtc is null || fecha >= FechaUltimoEstadoBecaUtc.Value)
        {
            EstadoBeca = EstadoActiva;
            FechaUltimoEstadoBecaUtc = fecha;
        }

        return new ResultadoCambioEstadoBeca(deltaActivadas, 0, deltaActivadas != 0);
    }

    public ResultadoCambioEstadoBeca AplicarCambioEstadoHistorial(
        string estadoNuevo,
        Guid? postulanteEstudianteId,
        DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        var estado = NormalizarCodigo(estadoNuevo, "estadoNuevo", LongitudMaximaEstado);
        EnriquecerPostulante(postulanteEstudianteId);

        if (estado == EstadoActiva)
        {
            return AplicarActivacion(postulanteEstudianteId, fechaEventoUtc);
        }

        var fecha = Truncar(fechaEventoUtc.ToUniversalTime());

        if (estado == EstadoSuspendida)
        {
            if (FechaUltimoEstadoBecaUtc is null || fecha >= FechaUltimoEstadoBecaUtc.Value)
            {
                EstadoBeca = EstadoSuspendida;
                FechaUltimoEstadoBecaUtc = fecha;
            }

            // En SUSPENDIDA se conserva intacta la marca de riesgo.
            return new ResultadoCambioEstadoBeca(0, 0, false);
        }

        if (EsEstadoTerminal(estado))
        {
            return AplicarEstadoTerminal(estado, fecha);
        }

        if (FechaUltimoEstadoBecaUtc is null || fecha >= FechaUltimoEstadoBecaUtc.Value)
        {
            EstadoBeca = estado;
            FechaUltimoEstadoBecaUtc = fecha;
        }

        return new ResultadoCambioEstadoBeca(0, 0, false);
    }

    public ResultadoCambioEstadoBeca AplicarFinalizacionReportable(DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        return AplicarEstadoTerminal(EstadoBecaFinalizada, Truncar(fechaEventoUtc.ToUniversalTime()));
    }

    public ResultadoCambioEstadoBeca RegistrarSenialRiesgo(string motivoControlado, DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        var motivo = NormalizarCodigo(motivoControlado, "motivoControlado", LongitudMaximaMotivoRiesgo);

        if (EsEstadoTerminal(EstadoBeca))
        {
            return new ResultadoCambioEstadoBeca(0, 0, false);
        }

        var fecha = Truncar(fechaEventoUtc.ToUniversalTime());
        if (FechaUltimaSenialRiesgoUtc is { } ultima && fecha < ultima)
        {
            return new ResultadoCambioEstadoBeca(0, 0, false);
        }

        FechaUltimaSenialRiesgoUtc = fecha;
        UltimoMotivoRiesgo = motivo;

        if (!EnRiesgoIncumplimiento)
        {
            EnRiesgoIncumplimiento = true;
            return new ResultadoCambioEstadoBeca(0, 1, true);
        }

        return new ResultadoCambioEstadoBeca(0, 0, false);
    }

    public ResultadoCambioEstadoBeca RegistrarEvaluacionFavorable(DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        var fecha = Truncar(fechaEventoUtc.ToUniversalTime());

        if (FechaUltimaSenialRiesgoUtc is { } ultima && fecha < ultima)
        {
            return new ResultadoCambioEstadoBeca(0, 0, false);
        }

        FechaUltimaSenialRiesgoUtc = fecha;

        if (EnRiesgoIncumplimiento)
        {
            EnRiesgoIncumplimiento = false;
            UltimoMotivoRiesgo = null;
            return new ResultadoCambioEstadoBeca(0, -1, true);
        }

        return new ResultadoCambioEstadoBeca(0, 0, false);
    }

    private ResultadoCambioEstadoBeca AplicarEstadoTerminal(string estadoTerminal, DateTimeOffset fechaUtc)
    {
        if (FechaUltimoEstadoBecaUtc is null || fechaUtc >= FechaUltimoEstadoBecaUtc.Value)
        {
            EstadoBeca = estadoTerminal;
            FechaUltimoEstadoBecaUtc = fechaUtc;
        }

        // DEC-03: cierres de oferta que nunca fueron activados y no poseen riesgo se excluyen.
        if (!FueActivada && !EnRiesgoIncumplimiento)
        {
            return new ResultadoCambioEstadoBeca(0, 0, false);
        }

        if (EnRiesgoIncumplimiento && EsEstadoTerminal(EstadoBeca))
        {
            EnRiesgoIncumplimiento = false;
            UltimoMotivoRiesgo = null;
            if (FechaUltimaSenialRiesgoUtc is null || fechaUtc > FechaUltimaSenialRiesgoUtc.Value)
            {
                FechaUltimaSenialRiesgoUtc = fechaUtc;
            }

            return new ResultadoCambioEstadoBeca(0, -1, true);
        }

        return new ResultadoCambioEstadoBeca(0, 0, false);
    }

    private void EnriquecerPostulante(Guid? postulanteEstudianteId)
    {
        if (PostulanteEstudianteId is null && postulanteEstudianteId is { } postulante && postulante != Guid.Empty)
        {
            PostulanteEstudianteId = postulante;
        }
    }

    private static string NormalizarCodigo(string? valor, string campo, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new IndicadorDireccionInvalidoException(campo, "es obligatorio");
        }

        var normalizado = valor.Trim().ToUpperInvariant();
        if (normalizado.Length > longitudMaxima)
        {
            throw new IndicadorDireccionInvalidoException(campo, $"no debe superar {longitudMaxima} caracteres");
        }

        return normalizado;
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new IndicadorDireccionInvalidoException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
