using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Indicadores.Agregados;

namespace Ascenso.Auditoria.Domain.Indicadores.Entidades;

/// <summary>
/// Proyección financiera separada por moneda ISO 4217 asociada a un <see cref="IndicadorDireccion"/> (RF-40).
/// Evita mezclar montos de monedas distintas o duplicar conteos operativos.
/// </summary>
public sealed class IndicadorDireccionPresupuesto : EntidadAuditable
{
    // Constructor requerido por EF Core.
    private IndicadorDireccionPresupuesto()
    {
        Moneda = string.Empty;
    }

    private IndicadorDireccionPresupuesto(
        Guid id,
        Guid indicadorDireccionId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string moneda,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset fechaProcesamientoUtc)
        : base(id, fechaProcesamientoUtc, IndicadorDireccion.SistemaId)
    {
        IndicadorDireccionId = indicadorDireccionId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Moneda = moneda;
        PresupuestoGestionado = 0m;
        PresupuestoEjecutado = 0m;
        PresupuestoComprometido = 0m;
        PresupuestoDisponible = 0m;
        UltimaActualizacionTiempoReal = fechaEventoUtc;
    }

    public Guid IndicadorDireccionId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public string Moneda { get; private set; }

    public decimal PresupuestoGestionado { get; private set; }

    public decimal PresupuestoEjecutado { get; private set; }

    public decimal PresupuestoComprometido { get; private set; }

    public decimal PresupuestoDisponible { get; private set; }

    public DateTimeOffset UltimaActualizacionTiempoReal { get; private set; }

    public static IndicadorDireccionPresupuesto Crear(
        Guid indicadorDireccionId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string moneda,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset fechaProcesamientoUtc)
    {
        Exigir(indicadorDireccionId != Guid.Empty, "indicadorDireccionId", "es obligatorio");
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        Exigir(fechaProcesamientoUtc != default, "fechaProcesamientoUtc", "es obligatoria");

        var monedaNormalizada = NormalizarMoneda(moneda);
        var procesamiento = Truncar(fechaProcesamientoUtc.ToUniversalTime());
        var fechaEvento = Truncar(fechaEventoUtc.ToUniversalTime());

        return new IndicadorDireccionPresupuesto(
            UuidV7.Nuevo(procesamiento),
            indicadorDireccionId,
            programaBecaId,
            periodoAcademicoId,
            monedaNormalizada,
            fechaEvento,
            procesamiento);
    }

    public static bool TryNormalizarMoneda(string? moneda, out string monedaNormalizada)
    {
        var limpia = moneda?.Trim().ToUpperInvariant() ?? string.Empty;
        if (limpia.Length == 3 && limpia.All(char.IsAsciiLetterUpper))
        {
            monedaNormalizada = limpia;
            return true;
        }

        monedaNormalizada = string.Empty;
        return false;
    }

    public static string NormalizarMoneda(string? moneda)
        => TryNormalizarMoneda(moneda, out var normalizada)
            ? normalizada
            : throw new IndicadorDireccionInvalidoException("moneda", "debe ser un código ISO 4217 de tres letras");

    public static decimal CalcularDisponible(decimal gestionado, decimal ejecutado, decimal comprometido)
        => Math.Max(0m, decimal.Round(gestionado - ejecutado - comprometido, 2, MidpointRounding.AwayFromZero));

    public static decimal CalcularPorcentajeEjecutado(decimal ejecutado, decimal gestionado)
    {
        if (gestionado <= 0m || ejecutado <= 0m)
        {
            return 0m;
        }

        var porcentaje = decimal.Round(
            ejecutado * 100m / gestionado,
            2,
            MidpointRounding.AwayFromZero);

        return Math.Clamp(porcentaje, 0m, 100m);
    }

    public void RegistrarPresupuestoAsignado(decimal monto, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarMontoYFechas(monto, fechaEventoUtc, fechaProcesamientoUtc);

        PresupuestoGestionado = Redondear(PresupuestoGestionado + Redondear(monto));
        RecalcularDisponibleYAuditoria(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void RegistrarDesembolsoConfirmado(decimal monto, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarMontoYFechas(monto, fechaEventoUtc, fechaProcesamientoUtc);

        PresupuestoEjecutado = Redondear(PresupuestoEjecutado + Redondear(monto));
        RecalcularDisponibleYAuditoria(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void RegistrarDesembolsoRevertido(decimal monto, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarMontoYFechas(monto, fechaEventoUtc, fechaProcesamientoUtc);

        PresupuestoEjecutado = Math.Max(0m, Redondear(PresupuestoEjecutado - Redondear(monto)));
        RecalcularDisponibleYAuditoria(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void AplicarDeltaComprometido(decimal deltaComprometido, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        Exigir(fechaProcesamientoUtc != default, "fechaProcesamientoUtc", "es obligatoria");

        if (deltaComprometido == 0m)
        {
            return;
        }

        PresupuestoComprometido = Math.Max(0m, Redondear(PresupuestoComprometido + Redondear(deltaComprometido)));
        RecalcularDisponibleYAuditoria(fechaEventoUtc, fechaProcesamientoUtc);
    }

    private void RecalcularDisponibleYAuditoria(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        PresupuestoDisponible = CalcularDisponible(PresupuestoGestionado, PresupuestoEjecutado, PresupuestoComprometido);

        var fechaEvento = Truncar(fechaEventoUtc.ToUniversalTime());
        if (fechaEvento > UltimaActualizacionTiempoReal)
        {
            UltimaActualizacionTiempoReal = fechaEvento;
        }

        ActualizarAuditoria(IndicadorDireccion.SistemaId, Truncar(fechaProcesamientoUtc.ToUniversalTime()));
    }

    private static void ValidarMontoYFechas(decimal monto, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        Exigir(monto > 0m, "monto", "debe ser mayor que cero");
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        Exigir(fechaProcesamientoUtc != default, "fechaProcesamientoUtc", "es obligatoria");
    }

    private static decimal Redondear(decimal valor)
        => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new IndicadorDireccionInvalidoException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
