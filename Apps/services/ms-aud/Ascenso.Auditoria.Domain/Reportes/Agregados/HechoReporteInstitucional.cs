using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Reportes.Agregados;

/// <summary>
/// Hecho append-only de la proyección de reportería institucional (RF-34). Solo
/// guarda identificadores, dimensiones y montos: ningún dato personal.
/// </summary>
public sealed class HechoReporteInstitucional : EntidadInmutable
{
    // Constructor requerido por EF Core.
    private HechoReporteInstitucional()
    {
        MicroservicioOrigen = string.Empty;
    }

    private HechoReporteInstitucional(
        Guid id,
        DateTimeOffset fechaRecepcion,
        Guid correlacionId,
        Guid eventoOrigenId,
        string microservicioOrigen,
        TipoHechoReporte tipoHecho,
        DateTimeOffset fechaHecho,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid? universidadAliadaId,
        Guid? carreraId,
        Guid? postulanteEstudianteId,
        Guid? becaId,
        decimal monto,
        string? moneda)
        : base(id, fechaRecepcion, SistemaId, correlacionId)
    {
        EventoOrigenId = eventoOrigenId;
        MicroservicioOrigen = microservicioOrigen;
        TipoHecho = tipoHecho;
        FechaHecho = fechaHecho;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        UniversidadAliadaId = universidadAliadaId;
        CarreraId = carreraId;
        PostulanteEstudianteId = postulanteEstudianteId;
        BecaId = becaId;
        Monto = monto;
        Moneda = moneda;
    }

    /// <summary>Autor técnico de los hechos proyectados (no son decisiones de un usuario).</summary>
    public static readonly Guid SistemaId = new("00000000-0000-0000-0000-000000000034");

    public Guid EventoOrigenId { get; }

    public string MicroservicioOrigen { get; }

    public TipoHechoReporte TipoHecho { get; }

    public DateTimeOffset FechaHecho { get; }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }

    public Guid? UniversidadAliadaId { get; }

    public Guid? CarreraId { get; }

    public Guid? PostulanteEstudianteId { get; }

    public Guid? BecaId { get; }

    /// <summary>Monto del hecho monetario; cero en los demás.</summary>
    public decimal Monto { get; }

    /// <summary>Código ISO 4217 del monto (por ejemplo <c>USD</c>).</summary>
    public string? Moneda { get; }

    public static HechoReporteInstitucional Registrar(
        Guid eventoOrigenId,
        Guid correlacionId,
        string microservicioOrigen,
        TipoHechoReporte tipoHecho,
        DateTimeOffset fechaHecho,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid? universidadAliadaId,
        Guid? carreraId,
        Guid? postulanteEstudianteId,
        Guid? becaId,
        decimal? monto,
        string? moneda,
        DateTimeOffset fechaRecepcion)
    {
        Exigir(eventoOrigenId != Guid.Empty, "eventId", "es obligatorio");
        Exigir(!string.IsNullOrWhiteSpace(microservicioOrigen), "producer", "es obligatorio");
        Exigir(fechaHecho != default, "occurredAt", "es obligatorio");
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");

        switch (tipoHecho)
        {
            case TipoHechoReporte.PostulacionRecibida:
                Exigir(postulanteEstudianteId is { } p && p != Guid.Empty, "postulanteEstudianteId", "es obligatorio para una postulación");
                break;
            case TipoHechoReporte.BecaActivada:
            case TipoHechoReporte.BecaFinalizada:
                Exigir(becaId is { } b && b != Guid.Empty, "becaId", "es obligatorio para un hecho de beca");
                break;
        }

        string? monedaNormalizada = null;
        if (tipoHecho.EsMonetario())
        {
            Exigir(monto is > 0, "monto", "debe ser mayor que cero");
            monedaNormalizada = moneda?.Trim().ToUpperInvariant();
            Exigir(monedaNormalizada is { Length: 3 } && monedaNormalizada.All(char.IsAsciiLetterUpper), "moneda", "debe ser un código ISO 4217 de tres letras");
        }

        var recepcion = Truncar(fechaRecepcion.ToUniversalTime());

        return new HechoReporteInstitucional(
            UuidV7.Nuevo(recepcion),
            recepcion,
            correlacionId == Guid.Empty ? eventoOrigenId : correlacionId,
            eventoOrigenId,
            microservicioOrigen.Trim(),
            tipoHecho,
            Truncar(fechaHecho.ToUniversalTime()),
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            postulanteEstudianteId,
            becaId,
            tipoHecho.EsMonetario() ? decimal.Round(monto!.Value, 2) : 0m,
            monedaNormalizada);
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new HechoReporteInvalidoException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
