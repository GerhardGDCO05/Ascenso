using System.Globalization;
using System.Text;
using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;

namespace Ascenso.Programas.Application.Programas.EventosIntegracion;

/// <summary>
/// Construye sobres <see cref="EventoIntegracion{MovimientoFinancieroPrograma}"/> deterministas
/// con snapshot completo del balance y clasificación de cierre conforme a <c>DEC-03</c>.
/// </summary>
public static class FabricaMovimientoFinancieroPrograma
{
    public const int VersionContrato = 1;

    public static EventoIntegracion<MovimientoFinancieroPrograma> CrearDesdePrograma(
        ProgramaBeca programa,
        string tipoOperacion,
        string periodoAcademicoId,
        decimal monto,
        Guid? movimientoId,
        Guid? becaId,
        Guid? reservaId,
        string? tipoCierre,
        Guid correlationId,
        DateTimeOffset occurredAt,
        Guid? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(programa);

        var fechaUtc = occurredAt.ToUniversalTime();
        var eventoId = eventId.HasValue && eventId.Value != Guid.Empty
            ? eventId.Value
            : UuidV7.Nuevo(fechaUtc);
        var correlacion = correlationId != Guid.Empty
            ? correlationId
            : UuidV7.Nuevo(fechaUtc);

        var ofertasPendientes = programa.ReservasPresupuestarias.Count(
            reserva => reserva.TipoReserva == TipoReservaPresupuestaria.OfertaBeca
                && reserva.Estado is EstadoReservaPresupuestaria.Reservada or EstadoReservaPresupuestaria.Confirmada);

        var reservasRenovacion = programa.ReservasPresupuestarias.Count(
            reserva => reserva.TipoReserva == TipoReservaPresupuestaria.Renovacion
                && reserva.Estado is EstadoReservaPresupuestaria.Reservada or EstadoReservaPresupuestaria.Confirmada);

        return new EventoIntegracion<MovimientoFinancieroPrograma>
        {
            EventId = eventoId,
            OccurredAt = fechaUtc,
            CorrelationId = correlacion,
            Producer = TiposHechoReportableProgramas.ProductorProgramas,
            AggregateId = programa.Id,
            AggregateVersion = programa.Version,
            Version = VersionContrato,
            Payload = new MovimientoFinancieroPrograma(
                ProgramaBecaId: programa.Id,
                PeriodoAcademicoId: periodoAcademicoId,
                BecaId: becaId,
                ReservaId: reservaId,
                MovimientoId: movimientoId,
                TipoOperacion: tipoOperacion,
                TipoCierre: tipoCierre,
                Monto: decimal.Round(monto, 2, MidpointRounding.AwayFromZero),
                Moneda: programa.Moneda,
                PresupuestoTotalAsignado: programa.PresupuestoTotalAsignado,
                MontoDesembolsadoEjecutado: programa.PresupuestoEjecutado,
                ComprometidoOfertasPendientes: programa.ComprometidoOfertasPendientes,
                ComprometidoBecasActivas: programa.ComprometidoBecasActivas,
                ComprometidoBecasSuspendidas: programa.ComprometidoBecasSuspendidas,
                ReservasRenovacionEnCurso: programa.ReservasRenovacionEnCurso,
                PresupuestoDisponible: programa.PresupuestoDisponible,
                OfertasPendientes: ofertasPendientes,
                BecasActivas: programa.CuposOcupados,
                BecasSuspendidas: programa.CuposSuspendidos,
                ReservasRenovacion: reservasRenovacion,
                CupoTotal: programa.CupoTotal,
                CuposOcupadosActivos: programa.CuposOcupados,
                CuposSuspendidos: programa.CuposSuspendidos,
                CuposRetenidosEnOfertas: programa.CuposReservados)
        };
    }

    public static EventoIntegracion<MovimientoFinancieroPrograma> CrearDesdeExpiracion(
        ResultadoExpiracionReserva resultado,
        Guid? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        var fechaUtc = resultado.OcurridoEn.ToUniversalTime();
        var eventoId = eventId.HasValue && eventId.Value != Guid.Empty
            ? eventId.Value
            : UuidV7.Nuevo(fechaUtc);
        var correlacion = resultado.CorrelacionId != Guid.Empty
            ? resultado.CorrelacionId
            : UuidV7.Nuevo(fechaUtc);

        return new EventoIntegracion<MovimientoFinancieroPrograma>
        {
            EventId = eventoId,
            OccurredAt = fechaUtc,
            CorrelationId = correlacion,
            Producer = TiposHechoReportableProgramas.ProductorProgramas,
            AggregateId = resultado.ProgramaBecaId,
            AggregateVersion = resultado.AggregateVersion,
            Version = VersionContrato,
            Payload = new MovimientoFinancieroPrograma(
                ProgramaBecaId: resultado.ProgramaBecaId,
                PeriodoAcademicoId: resultado.PeriodoAcademicoId,
                BecaId: null,
                ReservaId: resultado.ReservaId,
                MovimientoId: resultado.EventoId,
                TipoOperacion: TiposOperacionFinancieraPrograma.ExpiracionReserva,
                TipoCierre: TiposCierreFinancieroPrograma.OfertaExpirada,
                Monto: decimal.Round(resultado.MontoLiberado, 2, MidpointRounding.AwayFromZero),
                Moneda: resultado.Moneda,
                PresupuestoTotalAsignado: resultado.PresupuestoTotalAsignado,
                MontoDesembolsadoEjecutado: resultado.MontoDesembolsadoEjecutado,
                ComprometidoOfertasPendientes: resultado.ComprometidoOfertasPendientes,
                ComprometidoBecasActivas: resultado.ComprometidoBecasActivas,
                ComprometidoBecasSuspendidas: resultado.ComprometidoBecasSuspendidas,
                ReservasRenovacionEnCurso: resultado.ReservasRenovacionEnCurso,
                PresupuestoDisponible: resultado.PresupuestoDisponibleResultante,
                OfertasPendientes: resultado.OfertasPendientes,
                BecasActivas: resultado.BecasActivas,
                BecasSuspendidas: resultado.BecasSuspendidas,
                ReservasRenovacion: resultado.ReservasRenovacion,
                CupoTotal: resultado.CupoTotal,
                CuposOcupadosActivos: resultado.CuposOcupadosActivos,
                CuposSuspendidos: resultado.CuposSuspendidos,
                CuposRetenidosEnOfertas: resultado.CuposRetenidosEnOfertas)
        };
    }

    /// <summary>
    /// Clasifica el motivo de liberación de una reserva conforme a <c>DEC-03</c>,
    /// garantizando que ningún cierre de oferta se etiquete como <c>REVOCACION_DEFINITIVA</c>.
    /// </summary>
    public static string ResolverTipoCierreLiberacion(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return TiposCierreFinancieroPrograma.OfertaAnulada;
        }

        var normalizado = RemoverDiacriticos(motivo.Trim()).ToUpperInvariant();

        if (normalizado.Contains("RECHAZ", StringComparison.Ordinal))
        {
            return TiposCierreFinancieroPrograma.OfertaRechazada;
        }

        if (normalizado.Contains("EXPIR", StringComparison.Ordinal)
            || normalizado.Contains("TTL", StringComparison.Ordinal)
            || normalizado.Contains("VENC", StringComparison.Ordinal))
        {
            return TiposCierreFinancieroPrograma.OfertaExpirada;
        }

        return TiposCierreFinancieroPrograma.OfertaAnulada;
    }

    private static string RemoverDiacriticos(string texto)
    {
        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);

        foreach (var ch in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
