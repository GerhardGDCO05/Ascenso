using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;

namespace Ascenso.Auditoria.Domain.Tests.RF40_IndicadoresDireccion;

/// <summary>
/// Object Mother de entidades puras de dominio para las pruebas unitarias de RF-40 (HU 40.1).
/// </summary>
internal static class IndicadoresDireccionMother
{
    public static readonly DateTimeOffset FechaBase = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    public static IndicadorDireccion IndicadorInicial(
        Guid? programaBecaId = null,
        Guid? periodoAcademicoId = null,
        DateTimeOffset? fechaEventoUtc = null,
        DateTimeOffset? fechaProcesamientoUtc = null)
        => IndicadorDireccion.Crear(
            programaBecaId ?? Guid.NewGuid(),
            periodoAcademicoId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaBase,
            fechaProcesamientoUtc ?? FechaBase);

    public static IndicadorDireccionPresupuesto PresupuestoInicial(
        Guid? indicadorDireccionId = null,
        Guid? programaBecaId = null,
        Guid? periodoAcademicoId = null,
        string moneda = "USD",
        DateTimeOffset? fechaEventoUtc = null,
        DateTimeOffset? fechaProcesamientoUtc = null)
        => IndicadorDireccionPresupuesto.Crear(
            indicadorDireccionId ?? Guid.NewGuid(),
            programaBecaId ?? Guid.NewGuid(),
            periodoAcademicoId ?? Guid.NewGuid(),
            moneda,
            fechaEventoUtc ?? FechaBase,
            fechaProcesamientoUtc ?? FechaBase);

    public static EstadoBecaIndicador BecaOtorgada(
        Guid? becaId = null,
        Guid? programaBecaId = null,
        Guid? periodoAcademicoId = null,
        Guid? postulanteId = null,
        DateTimeOffset? fechaEstadoUtc = null)
        => EstadoBecaIndicador.CrearInicial(
            becaId ?? Guid.NewGuid(),
            programaBecaId ?? Guid.NewGuid(),
            periodoAcademicoId ?? Guid.NewGuid(),
            postulanteId ?? Guid.NewGuid(),
            EstadoBecaIndicador.EstadoOtorgada,
            fueActivada: false,
            fechaEstadoUtc ?? FechaBase);

    public static EstadoBecaIndicador BecaActivada(
        Guid? becaId = null,
        Guid? programaBecaId = null,
        Guid? periodoAcademicoId = null,
        Guid? postulanteId = null,
        DateTimeOffset? fechaActivacionUtc = null)
    {
        var beca = BecaOtorgada(becaId, programaBecaId, periodoAcademicoId, postulanteId, fechaActivacionUtc);
        beca.AplicarActivacion(postulanteId ?? beca.PostulanteEstudianteId, fechaActivacionUtc ?? FechaBase);
        return beca;
    }

    public static EstadoPostulacionIndicador PostulacionRecibida(
        Guid? clavePostulacion = null,
        Guid? programaBecaId = null,
        Guid? periodoAcademicoId = null,
        Guid? postulanteId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => EstadoPostulacionIndicador.RegistrarRecibida(
            clavePostulacion ?? Guid.NewGuid(),
            programaBecaId ?? Guid.NewGuid(),
            periodoAcademicoId ?? Guid.NewGuid(),
            postulanteId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaBase);
}
