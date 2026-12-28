using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

public sealed record MovimientoFinancieroPrograma(
    [property: JsonRequired, JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonRequired, JsonPropertyName("periodoAcademicoId")] string PeriodoAcademicoId,
    [property: JsonPropertyName("becaId")] Guid? BecaId,
    [property: JsonPropertyName("reservaId")] Guid? ReservaId,
    [property: JsonPropertyName("movimientoId")] Guid? MovimientoId,
    [property: JsonRequired, JsonPropertyName("tipoOperacion")] string TipoOperacion,
    [property: JsonPropertyName("tipoCierre")] string? TipoCierre,
    [property: JsonRequired, JsonPropertyName("monto")] decimal Monto,
    [property: JsonRequired, JsonPropertyName("moneda")] string Moneda,
    [property: JsonRequired, JsonPropertyName("presupuestoTotalAsignado")] decimal PresupuestoTotalAsignado,
    [property: JsonRequired, JsonPropertyName("montoDesembolsadoEjecutado")] decimal MontoDesembolsadoEjecutado,
    [property: JsonRequired, JsonPropertyName("comprometidoOfertasPendientes")] decimal ComprometidoOfertasPendientes,
    [property: JsonRequired, JsonPropertyName("comprometidoBecasActivas")] decimal ComprometidoBecasActivas,
    [property: JsonRequired, JsonPropertyName("comprometidoBecasSuspendidas")] decimal ComprometidoBecasSuspendidas,
    [property: JsonRequired, JsonPropertyName("reservasRenovacionEnCurso")] decimal ReservasRenovacionEnCurso,
    [property: JsonRequired, JsonPropertyName("presupuestoDisponible")] decimal PresupuestoDisponible,
    [property: JsonRequired, JsonPropertyName("ofertasPendientes")] int OfertasPendientes,
    [property: JsonRequired, JsonPropertyName("becasActivas")] int BecasActivas,
    [property: JsonRequired, JsonPropertyName("becasSuspendidas")] int BecasSuspendidas,
    [property: JsonRequired, JsonPropertyName("reservasRenovacion")] int ReservasRenovacion,
    [property: JsonRequired, JsonPropertyName("cupoTotal")] int CupoTotal,
    [property: JsonRequired, JsonPropertyName("cuposOcupadosActivos")] int CuposOcupadosActivos,
    [property: JsonRequired, JsonPropertyName("cuposSuspendidos")] int CuposSuspendidos,
    [property: JsonRequired, JsonPropertyName("cuposRetenidosEnOfertas")] int CuposRetenidosEnOfertas);
