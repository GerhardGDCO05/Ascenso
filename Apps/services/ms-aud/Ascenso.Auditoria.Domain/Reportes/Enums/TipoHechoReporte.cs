namespace Ascenso.Auditoria.Domain.Reportes.Enums;

/// <summary>
/// Hechos de negocio que alimentan la reportería institucional (RF-34) y el
/// reporte de impacto para donantes (RF-33).
/// </summary>
public enum TipoHechoReporte
{
    PostulacionRecibida = 1,
    BecaActivada = 2,
    BecaFinalizada = 3,
    PresupuestoAsignado = 4,
    DesembolsoConfirmado = 5,
    DesembolsoRevertido = 6,
    FondoDonanteAsignado = 7,
    ResultadoAcademicoRegistrado = 8,
}

/// <summary>
/// Códigos en MAYÚSCULAS usados por el contrato de integración y PostgreSQL.
/// </summary>
public static class CodigoTipoHechoReporte
{
    private static readonly Dictionary<TipoHechoReporte, string> _codigos = new()
    {
        [TipoHechoReporte.PostulacionRecibida] = "POSTULACION_RECIBIDA",
        [TipoHechoReporte.BecaActivada] = "BECA_ACTIVADA",
        [TipoHechoReporte.BecaFinalizada] = "BECA_FINALIZADA",
        [TipoHechoReporte.PresupuestoAsignado] = "PRESUPUESTO_ASIGNADO",
        [TipoHechoReporte.DesembolsoConfirmado] = "DESEMBOLSO_CONFIRMADO",
        [TipoHechoReporte.DesembolsoRevertido] = "DESEMBOLSO_REVERTIDO",
        [TipoHechoReporte.FondoDonanteAsignado] = "FONDO_DONANTE_ASIGNADO",
        [TipoHechoReporte.ResultadoAcademicoRegistrado] = "RESULTADO_ACADEMICO_REGISTRADO",
    };

    private static readonly Dictionary<string, TipoHechoReporte> _tipos =
        _codigos.ToDictionary(par => par.Value, par => par.Key, StringComparer.Ordinal);

    public static string ACodigo(this TipoHechoReporte tipo)
        => _codigos.TryGetValue(tipo, out var codigo)
            ? codigo
            : throw new ArgumentOutOfRangeException(nameof(tipo), "El tipo de hecho no es válido.");

    public static bool TryDesdeCodigo(string? codigo, out TipoHechoReporte tipo)
        => _tipos.TryGetValue(codigo?.Trim().ToUpperInvariant() ?? string.Empty, out tipo);

    public static TipoHechoReporte DesdeCodigo(string codigo)
        => TryDesdeCodigo(codigo, out var tipo)
            ? tipo
            : throw new ArgumentOutOfRangeException(nameof(codigo), $"'{codigo}' no es un tipo de hecho válido.");

    /// <summary>Indica si el hecho debe traer un monto.</summary>
    public static bool EsMonetario(this TipoHechoReporte tipo)
        => tipo is TipoHechoReporte.PresupuestoAsignado
            or TipoHechoReporte.DesembolsoConfirmado
            or TipoHechoReporte.DesembolsoRevertido
            or TipoHechoReporte.FondoDonanteAsignado;
}
