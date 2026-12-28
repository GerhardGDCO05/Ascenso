namespace Ascenso.Auditoria.Domain.Reportes.Financiero;

/// <summary>Fotografía de MS-PRG. La versión ordena los cortes, no la fecha de recepción.</summary>
public sealed record CorteFinanciero(
    Guid EventoId, Guid ProgramaBecaId, int Version, DateTimeOffset FechaCorte,
    string PeriodoAcademicoId, string Moneda, string TipoOperacion, string? TipoCierre, decimal Monto,
    decimal PresupuestoTotalAsignado, decimal MontoDesembolsadoEjecutado,
    decimal ComprometidoOfertasPendientes, decimal ComprometidoBecasActivas,
    decimal ComprometidoBecasSuspendidas, decimal ReservasRenovacionEnCurso, decimal PresupuestoDisponible,
    int OfertasPendientes, int BecasActivas, int BecasSuspendidas, int ReservasRenovacion,
    int CupoTotal, int CuposOcupadosActivos, int CuposSuspendidos, int CuposRetenidosEnOfertas)
{
    public decimal PresupuestoReservado => ComprometidoOfertasPendientes + ReservasRenovacionEnCurso;
    public decimal Comprometido => PresupuestoReservado + ComprometidoBecasActivas + ComprometidoBecasSuspendidas;
    public int CuposDisponibles => CupoTotal - CuposOcupadosActivos - CuposSuspendidos - CuposRetenidosEnOfertas;

    public void Validar()
    {
        if (EventoId == Guid.Empty || ProgramaBecaId == Guid.Empty || Version <= 0 || FechaCorte == default
            || string.IsNullOrWhiteSpace(PeriodoAcademicoId) || string.IsNullOrWhiteSpace(Moneda))
        {
            throw new ArgumentException("El corte financiero requiere identidad, versión, fecha, periodo y moneda.");
        }

        if (PresupuestoTotalAsignado < 0 || MontoDesembolsadoEjecutado < 0 || ComprometidoOfertasPendientes < 0
            || ComprometidoBecasActivas < 0 || ComprometidoBecasSuspendidas < 0 || ReservasRenovacionEnCurso < 0
            || PresupuestoDisponible < 0 || PresupuestoTotalAsignado != MontoDesembolsadoEjecutado + Comprometido + PresupuestoDisponible
            || OfertasPendientes < 0 || BecasActivas < 0 || BecasSuspendidas < 0 || ReservasRenovacion < 0
            || CupoTotal < 0 || CuposOcupadosActivos < 0 || CuposSuspendidos < 0 || CuposRetenidosEnOfertas < 0
            || (long)CuposOcupadosActivos + CuposSuspendidos + CuposRetenidosEnOfertas > CupoTotal)
        {
            throw new ArgumentException("El presupuesto o los cupos incumplen RN-PRG-03.");
        }

        var valido = TipoOperacion switch
        {
            "REVOCACION" => TipoCierre == "REVOCACION_DEFINITIVA" && Monto >= 0,
            "LIBERACION_RESERVA" => TipoCierre is "OFERTA_RECHAZADA" or "OFERTA_EXPIRADA" or "OFERTA_ANULADA",
            "EXPIRACION_RESERVA" => TipoCierre == "OFERTA_EXPIRADA",
            "ASIGNACION_PRESUPUESTO" or "REAJUSTE_DONANTE" or "RESERVA_OFERTA" or "RESERVA_RENOVACION"
                or "ACTIVACION_RESERVA" or "DESEMBOLSO_CONFIRMADO" or "SUSPENSION" or "REANUDACION"
                or "CONCLUSION_BECA" or "CIERRE_PERIODO" => TipoCierre is null,
            _ => false
        };
        if (!valido)
        {
            throw new ArgumentException("Operación o tipo de cierre incompatible con DEC-03.");
        }
    }
}
