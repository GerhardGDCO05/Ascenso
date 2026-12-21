using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Reportes.Agregados;

/// <summary>
/// Constancia append-only de cada reporte de impacto exportado (HU-33B): quién lo generó,
/// con qué filtros, su fecha de corte y la huella SHA-256 del archivo. El identificador
/// aparece en el sello institucional como código de verificación.
/// </summary>
public sealed class ExportacionReporteImpacto : EntidadInmutable
{
    public const int LongitudHash = 64;

    // Constructor requerido por EF Core.
    private ExportacionReporteImpacto()
    {
        HashSha256 = string.Empty;
    }

    private ExportacionReporteImpacto(
        Guid id,
        DateTimeOffset fechaGeneracion,
        Guid generadoPorUsuarioId,
        Guid donanteId,
        Guid? periodoAcademicoId,
        Guid? programaBecaId,
        FormatoExportacion formato,
        DateTimeOffset fechaCorteDatos,
        string hashSha256,
        long tamanioBytes,
        long numeroBecarios,
        bool incluyeCasosIndividuales)
        : base(id, fechaGeneracion, generadoPorUsuarioId, id)
    {
        DonanteId = donanteId;
        PeriodoAcademicoId = periodoAcademicoId;
        ProgramaBecaId = programaBecaId;
        Formato = formato;
        FechaCorteDatos = fechaCorteDatos;
        HashSha256 = hashSha256;
        TamanioBytes = tamanioBytes;
        NumeroBecarios = numeroBecarios;
        IncluyeCasosIndividuales = incluyeCasosIndividuales;
        SelloInstitucionalIncluido = true;
    }

    public Guid DonanteId { get; }

    public Guid? PeriodoAcademicoId { get; }

    public Guid? ProgramaBecaId { get; }

    public FormatoExportacion Formato { get; }

    public DateTimeOffset FechaCorteDatos { get; }

    /// <summary>Huella SHA-256 del archivo en hexadecimal (minúsculas).</summary>
    public string HashSha256 { get; }

    public long TamanioBytes { get; }

    public long NumeroBecarios { get; }

    public bool IncluyeCasosIndividuales { get; }

    /// <summary>Todo reporte exportado lleva el sello institucional.</summary>
    public bool SelloInstitucionalIncluido { get; }

    public static ExportacionReporteImpacto Registrar(
        Guid id,
        Guid generadoPorUsuarioId,
        Guid donanteId,
        Guid? periodoAcademicoId,
        Guid? programaBecaId,
        FormatoExportacion formato,
        DateTimeOffset fechaCorteDatos,
        string hashSha256,
        long tamanioBytes,
        long numeroBecarios,
        bool incluyeCasosIndividuales,
        DateTimeOffset fechaGeneracion)
    {
        if (donanteId == Guid.Empty)
        {
            throw new ArgumentException("El donante es obligatorio.", nameof(donanteId));
        }

        if (!Enum.IsDefined(formato))
        {
            throw new ArgumentOutOfRangeException(nameof(formato), "El formato no es válido.");
        }

        if (hashSha256 is not { Length: LongitudHash } || !hashSha256.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f'))
        {
            throw new ArgumentException("La huella debe ser un SHA-256 hexadecimal en minúsculas.", nameof(hashSha256));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tamanioBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(numeroBecarios);

        return new ExportacionReporteImpacto(
            id,
            Truncar(fechaGeneracion.ToUniversalTime()),
            generadoPorUsuarioId,
            donanteId,
            periodoAcademicoId,
            programaBecaId,
            formato,
            Truncar(fechaCorteDatos.ToUniversalTime()),
            hashSha256,
            tamanioBytes,
            numeroBecarios,
            incluyeCasosIndividuales);
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
