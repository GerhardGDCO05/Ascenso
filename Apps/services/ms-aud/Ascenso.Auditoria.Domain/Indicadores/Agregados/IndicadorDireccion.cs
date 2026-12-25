using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Indicadores.Agregados;

/// <summary>
/// Proyección CQRS de indicadores clave de Dirección por programa de becas y periodo académico (RF-40 / HU 40.1).
/// No almacena PII ni ingreso familiar individual (RN-AUD-02).
/// </summary>
public sealed class IndicadorDireccion : EntidadAuditable
{
    /// <summary>Autor técnico de las actualizaciones automáticas de la proyección de indicadores.</summary>
    public static readonly Guid SistemaId = new("00000000-0000-0000-0000-000000000040");

    // Constructor requerido por EF Core.
    private IndicadorDireccion()
    {
    }

    private IndicadorDireccion(
        Guid id,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset fechaProcesamientoUtc)
        : base(id, fechaProcesamientoUtc, SistemaId)
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        PostulantesRecibidos = 0;
        PostulantesActivosCiclo = 0;
        BecasActivadas = 0;
        TasaAprobacionPorcentaje = 0m;
        BecariosEnRiesgoIncumplimiento = 0;
        UltimaActualizacionTiempoReal = fechaEventoUtc;
    }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public int PostulantesRecibidos { get; private set; }

    public int PostulantesActivosCiclo { get; private set; }

    public int BecasActivadas { get; private set; }

    public decimal TasaAprobacionPorcentaje { get; private set; }

    public int BecariosEnRiesgoIncumplimiento { get; private set; }

    public DateTimeOffset UltimaActualizacionTiempoReal { get; private set; }

    public static IndicadorDireccion Crear(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset fechaProcesamientoUtc)
    {
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        Exigir(fechaProcesamientoUtc != default, "fechaProcesamientoUtc", "es obligatoria");

        var procesamiento = Truncar(fechaProcesamientoUtc.ToUniversalTime());
        var fechaEvento = Truncar(fechaEventoUtc.ToUniversalTime());

        return new IndicadorDireccion(
            UuidV7.Nuevo(procesamiento),
            programaBecaId,
            periodoAcademicoId,
            fechaEvento,
            procesamiento);
    }

    /// <summary>
    /// Calcula la tasa de aprobación porcentual acotada al rango <c>[0.00, 100.00]</c>.
    /// Retorna <c>0.00</c> cuando no existen postulantes recibidos.
    /// </summary>
    public static decimal CalcularTasaAprobacion(long becasActivadas, long postulantesRecibidos)
    {
        if (postulantesRecibidos <= 0 || becasActivadas <= 0)
        {
            return 0m;
        }

        var tasa = decimal.Round(
            becasActivadas * 100m / postulantesRecibidos,
            2,
            MidpointRounding.AwayFromZero);

        return Math.Clamp(tasa, 0m, 100m);
    }

    public void RegistrarPostulacionRecibida(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarFechas(fechaEventoUtc, fechaProcesamientoUtc);

        PostulantesRecibidos++;
        PostulantesActivosCiclo++;
        TasaAprobacionPorcentaje = CalcularTasaAprobacion(BecasActivadas, PostulantesRecibidos);
        AvanzarMarcasTemporales(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void AplicarDeltaPostulantesActivos(int delta, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarFechas(fechaEventoUtc, fechaProcesamientoUtc);

        if (delta == 0)
        {
            return;
        }

        PostulantesActivosCiclo = Math.Max(0, PostulantesActivosCiclo + delta);
        AvanzarMarcasTemporales(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void RegistrarBecaActivada(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarFechas(fechaEventoUtc, fechaProcesamientoUtc);

        BecasActivadas++;
        TasaAprobacionPorcentaje = CalcularTasaAprobacion(BecasActivadas, PostulantesRecibidos);
        AvanzarMarcasTemporales(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void AplicarDeltaBecariosEnRiesgo(int delta, DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarFechas(fechaEventoUtc, fechaProcesamientoUtc);

        if (delta == 0)
        {
            return;
        }

        BecariosEnRiesgoIncumplimiento = Math.Max(0, BecariosEnRiesgoIncumplimiento + delta);
        AvanzarMarcasTemporales(fechaEventoUtc, fechaProcesamientoUtc);
    }

    public void RegistrarActualizacionFinanciera(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        ValidarFechas(fechaEventoUtc, fechaProcesamientoUtc);
        AvanzarMarcasTemporales(fechaEventoUtc, fechaProcesamientoUtc);
    }

    private void AvanzarMarcasTemporales(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        var fechaEvento = Truncar(fechaEventoUtc.ToUniversalTime());
        if (fechaEvento > UltimaActualizacionTiempoReal)
        {
            UltimaActualizacionTiempoReal = fechaEvento;
        }

        ActualizarAuditoria(SistemaId, Truncar(fechaProcesamientoUtc.ToUniversalTime()));
    }

    private static void ValidarFechas(DateTimeOffset fechaEventoUtc, DateTimeOffset fechaProcesamientoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        Exigir(fechaProcesamientoUtc != default, "fechaProcesamientoUtc", "es obligatoria");
    }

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
