using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;

/// <summary>
/// Constancia append-only de cada paquete entregado a un ente regulador o auditor externo
/// (HU-36B): plantilla usada, quién lo pidió con segundo factor, fecha de corte, totales
/// netos por moneda, verificación de sumas y huella SHA-256 del ZIP.
/// </summary>
public sealed class ExportacionAuditoriaExterna : EntidadInmutable
{
    public const int LongitudHash = 64;

    // Constructor requerido por EF Core.
    private ExportacionAuditoriaExterna()
    {
        PeriodosAcademicosIds = [];
        NetoDesembolsadoPorMoneda = string.Empty;
        HashSha256 = string.Empty;
    }

    private ExportacionAuditoriaExterna(Guid id, DateTimeOffset fecha, Guid usuarioId)
        : base(id, fecha, usuarioId, id)
    {
        PeriodosAcademicosIds = [];
        NetoDesembolsadoPorMoneda = string.Empty;
        HashSha256 = string.Empty;
    }

    public Guid PlantillaId { get; private init; }

    public Guid[] PeriodosAcademicosIds { get; private init; }

    public FormatoExportacion FormatoResumen { get; private init; }

    public DateTimeOffset FechaCorteDatos { get; private init; }

    /// <summary>Siempre verdadero: sin segundo factor no se registra la exportación.</summary>
    public bool Verificado2FAEnSolicitud { get; private init; }

    /// <summary>Siempre verdadero: si las sumas no cuadran el paquete no se entrega.</summary>
    public bool SumatoriaDesembolsosVerificada { get; private init; }

    /// <summary>Neto desembolsado por moneda, p. ej. <c>USD=1500.00;VES=20.00</c>.</summary>
    public string NetoDesembolsadoPorMoneda { get; private init; }

    public int NumeroMovimientos { get; private init; }

    public int NumeroBecarios { get; private init; }

    public string HashSha256 { get; private init; }

    public long TamanioBytes { get; private init; }

    public static ExportacionAuditoriaExterna Registrar(
        Guid id,
        PlantillaExportacionAuditoria plantilla,
        Guid usuarioId,
        bool verificado2FA,
        bool sumatoriaVerificada,
        string netoPorMoneda,
        int numeroMovimientos,
        int numeroBecarios,
        DateTimeOffset fechaCorte,
        string hashSha256,
        long tamanioBytes,
        DateTimeOffset fechaGeneracion)
    {
        ArgumentNullException.ThrowIfNull(plantilla);
        plantilla.ExigirActiva();

        if (!verificado2FA)
        {
            throw new SegundoFactorNoVerificadoException();
        }

        if (!sumatoriaVerificada)
        {
            throw new SumatoriaDesembolsosNoCuadraException("no se completó la verificación");
        }

        if (hashSha256 is not { Length: LongitudHash } || !hashSha256.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f'))
        {
            throw new ArgumentException("La huella debe ser un SHA-256 hexadecimal en minúsculas.", nameof(hashSha256));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tamanioBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(numeroMovimientos);
        ArgumentOutOfRangeException.ThrowIfNegative(numeroBecarios);

        return new ExportacionAuditoriaExterna(id, Truncar(fechaGeneracion.ToUniversalTime()), usuarioId)
        {
            PlantillaId = plantilla.Id,
            PeriodosAcademicosIds = plantilla.PeriodosAcademicosIds.ToArray(),
            FormatoResumen = plantilla.FormatoPreferido,
            FechaCorteDatos = Truncar(fechaCorte.ToUniversalTime()),
            Verificado2FAEnSolicitud = true,
            SumatoriaDesembolsosVerificada = true,
            NetoDesembolsadoPorMoneda = netoPorMoneda ?? string.Empty,
            NumeroMovimientos = numeroMovimientos,
            NumeroBecarios = numeroBecarios,
            HashSha256 = hashSha256,
            TamanioBytes = tamanioBytes,
        };
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
