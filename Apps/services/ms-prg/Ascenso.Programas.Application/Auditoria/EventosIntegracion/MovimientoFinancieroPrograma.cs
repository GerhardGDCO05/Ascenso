using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Códigos oficiales de <see cref="MovimientoFinancieroPrograma.TipoOperacion"/> publicados por MS-PRG hacia MS-AUD (RF-23).
/// </summary>
public static class TiposOperacionFinancieraPrograma
{
    public const string AsignacionPresupuesto = "ASIGNACION_PRESUPUESTO";
    public const string ReajusteDonante = "REAJUSTE_DONANTE";
    public const string ReservaOferta = "RESERVA_OFERTA";
    public const string ReservaRenovacion = "RESERVA_RENOVACION";
    public const string ActivacionReserva = "ACTIVACION_RESERVA";
    public const string LiberacionReserva = "LIBERACION_RESERVA";
    public const string ExpiracionReserva = "EXPIRACION_RESERVA";
    public const string DesembolsoConfirmado = "DESEMBOLSO_CONFIRMADO";
    public const string Suspension = "SUSPENSION";
    public const string Reanudacion = "REANUDACION";
    public const string Revocacion = "REVOCACION";
    public const string ConclusionBeca = "CONCLUSION_BECA";
    public const string CierrePeriodo = "CIERRE_PERIODO";
}

/// <summary>
/// Clasificación de cierre conforme a <c>DEC-03</c> del DDD V7.
/// </summary>
public static class TiposCierreFinancieroPrograma
{
    public const string OfertaRechazada = "OFERTA_RECHAZADA";
    public const string OfertaExpirada = "OFERTA_EXPIRADA";
    public const string OfertaAnulada = "OFERTA_ANULADA";
    public const string RevocacionDefinitiva = "REVOCACION_DEFINITIVA";
}

/// <summary>
/// Contrato oficial v1 del evento financiero unificado publicado por MS-PRG en el exchange
/// <c>Ascenso.Programas:MovimientoFinancieroPrograma</c> para la proyección de RF-23 en MS-AUD.
/// </summary>
public sealed record MovimientoFinancieroPrograma(
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] string PeriodoAcademicoId,
    [property: JsonPropertyName("becaId")] Guid? BecaId,
    [property: JsonPropertyName("reservaId")] Guid? ReservaId,
    [property: JsonPropertyName("movimientoId")] Guid? MovimientoId,
    [property: JsonPropertyName("tipoOperacion")] string TipoOperacion,
    [property: JsonPropertyName("tipoCierre")] string? TipoCierre,
    [property: JsonPropertyName("monto")] decimal Monto,
    [property: JsonPropertyName("moneda")] string Moneda,
    [property: JsonPropertyName("presupuestoTotalAsignado")] decimal PresupuestoTotalAsignado,
    [property: JsonPropertyName("montoDesembolsadoEjecutado")] decimal MontoDesembolsadoEjecutado,
    [property: JsonPropertyName("comprometidoOfertasPendientes")] decimal ComprometidoOfertasPendientes,
    [property: JsonPropertyName("comprometidoBecasActivas")] decimal ComprometidoBecasActivas,
    [property: JsonPropertyName("comprometidoBecasSuspendidas")] decimal ComprometidoBecasSuspendidas,
    [property: JsonPropertyName("reservasRenovacionEnCurso")] decimal ReservasRenovacionEnCurso,
    [property: JsonPropertyName("presupuestoDisponible")] decimal PresupuestoDisponible,
    [property: JsonPropertyName("ofertasPendientes")] int OfertasPendientes,
    [property: JsonPropertyName("becasActivas")] int BecasActivas,
    [property: JsonPropertyName("becasSuspendidas")] int BecasSuspendidas,
    [property: JsonPropertyName("reservasRenovacion")] int ReservasRenovacion,
    [property: JsonPropertyName("cupoTotal")] int CupoTotal,
    [property: JsonPropertyName("cuposOcupadosActivos")] int CuposOcupadosActivos,
    [property: JsonPropertyName("cuposSuspendidos")] int CuposSuspendidos,
    [property: JsonPropertyName("cuposRetenidosEnOfertas")] int CuposRetenidosEnOfertas);
