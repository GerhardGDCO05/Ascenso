using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Indicadores.Entidades;

/// <summary>
/// Registro append-only de idempotencia (<c>C8</c>) para eventos proyectados en los indicadores de Dirección (RF-40).
/// </summary>
public sealed class EventoProcesadoIndicador
{
    public const int LongitudMaximaTipoEvento = 80;

    // Constructor requerido por EF Core.
    private EventoProcesadoIndicador()
    {
        TipoEvento = string.Empty;
    }

    private EventoProcesadoIndicador(
        Guid eventoOrigenId,
        string tipoEvento,
        DateTimeOffset fechaProcesamientoUtc)
    {
        EventoOrigenId = eventoOrigenId;
        TipoEvento = tipoEvento;
        FechaProcesamientoUtc = fechaProcesamientoUtc;
    }

    public Guid EventoOrigenId { get; }

    public string TipoEvento { get; }

    public DateTimeOffset FechaProcesamientoUtc { get; }

    public static EventoProcesadoIndicador Crear(
        Guid eventoOrigenId,
        string tipoEvento,
        DateTimeOffset fechaProcesamientoUtc)
    {
        if (eventoOrigenId == Guid.Empty)
        {
            throw new IndicadorDireccionInvalidoException("eventoOrigenId", "es obligatorio");
        }

        if (string.IsNullOrWhiteSpace(tipoEvento))
        {
            throw new IndicadorDireccionInvalidoException("tipoEvento", "es obligatorio");
        }

        var tipoNormalizado = tipoEvento.Trim().ToUpperInvariant();
        if (tipoNormalizado.Length > LongitudMaximaTipoEvento)
        {
            throw new IndicadorDireccionInvalidoException("tipoEvento", $"no debe superar {LongitudMaximaTipoEvento} caracteres");
        }

        if (fechaProcesamientoUtc == default)
        {
            throw new IndicadorDireccionInvalidoException("fechaProcesamientoUtc", "es obligatoria");
        }

        return new EventoProcesadoIndicador(
            eventoOrigenId,
            tipoNormalizado,
            Truncar(fechaProcesamientoUtc.ToUniversalTime()));
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
