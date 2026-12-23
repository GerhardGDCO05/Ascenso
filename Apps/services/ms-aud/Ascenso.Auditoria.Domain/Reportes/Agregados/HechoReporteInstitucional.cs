using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Reportes.Agregados;

/// <summary>
/// Hecho append-only de la proyección de reportería institucional (RF-34) y de impacto
/// a donantes (RF-33). Solo guarda identificadores, dimensiones, montos, el rango de
/// ingreso familiar y el promedio académico: nunca el ingreso exacto ni datos personales.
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
        string? moneda,
        Guid? donanteId,
        string? rangoIngresoFamiliar,
        decimal? promedioAcademico)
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
        DonanteId = donanteId;
        RangoIngresoFamiliar = rangoIngresoFamiliar;
        PromedioAcademico = promedioAcademico;
    }

    /// <summary>Promedio máximo de la escala académica venezolana (0 a 20).</summary>
    public const decimal PromedioMaximo = 20m;

    /// <summary>Longitud máxima del código de rango de ingreso familiar.</summary>
    public const int LongitudMaximaRango = 30;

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

    /// <summary>Donante que aporta el fondo (solo en <c>FONDO_DONANTE_ASIGNADO</c>).</summary>
    public Guid? DonanteId { get; }

    /// <summary>
    /// Código del rango de ingreso familiar definido por MS-POS (por ejemplo <c>RANGO_2</c>).
    /// Nunca un monto: el ingreso exacto no sale de MS-POS.
    /// </summary>
    public string? RangoIngresoFamiliar { get; }

    /// <summary>Promedio académico del periodo (solo en <c>RESULTADO_ACADEMICO_REGISTRADO</c>).</summary>
    public decimal? PromedioAcademico { get; }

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
        DateTimeOffset fechaRecepcion,
        Guid? donanteId = null,
        string? rangoIngresoFamiliar = null,
        decimal? promedioAcademico = null)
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
            case TipoHechoReporte.FondoDonanteAsignado:
                Exigir(donanteId is { } d && d != Guid.Empty, "donanteId", "es obligatorio para un fondo de donante");
                break;
            case TipoHechoReporte.ResultadoAcademicoRegistrado:
                Exigir(becaId is { } r && r != Guid.Empty, "becaId", "es obligatorio para un resultado académico");
                Exigir(promedioAcademico is >= 0 and <= PromedioMaximo, "promedioAcademico", "debe estar entre 0 y 20");
                break;
        }

        var rango = string.IsNullOrWhiteSpace(rangoIngresoFamiliar) ? null : rangoIngresoFamiliar.Trim().ToUpperInvariant();
        Exigir(rango is null || EsCodigoRango(rango), "rangoIngresoFamiliar", "debe ser un código de rango (letras, dígitos y '_', empezando por letra), nunca un monto");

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
            monedaNormalizada,
            tipoHecho == TipoHechoReporte.FondoDonanteAsignado ? donanteId : null,
            tipoHecho == TipoHechoReporte.BecaActivada ? rango : null,
            tipoHecho == TipoHechoReporte.ResultadoAcademicoRegistrado ? decimal.Round(promedioAcademico!.Value, 2) : null);
    }

    private static bool EsCodigoRango(string codigo)
        => codigo.Length <= LongitudMaximaRango
            && char.IsAsciiLetterUpper(codigo[0])
            && codigo.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');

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
