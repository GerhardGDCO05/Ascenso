using Ascenso.Programas.Domain.Comun;

namespace Ascenso.Programas.Domain.Programas.Entidades;

/// <summary>
/// Cuota programada perteneciente a un <see cref="PlanDesembolsoPrograma"/>.
/// </summary>
public sealed class CuotaPlanDesembolso : EntidadAuditable<Guid>
{
    private CuotaPlanDesembolso()
    {
    }

    private CuotaPlanDesembolso(
        Guid id,
        Guid planDesembolsoProgramaId,
        int numeroCuota,
        DateOnly fechaProgramada,
        decimal monto,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        PlanDesembolsoProgramaId = planDesembolsoProgramaId;
        NumeroCuota = numeroCuota;
        FechaProgramada = fechaProgramada;
        Monto = monto;
    }

    public Guid PlanDesembolsoProgramaId { get; private set; }

    public int NumeroCuota { get; private set; }

    public DateOnly FechaProgramada { get; private set; }

    public decimal Monto { get; private set; }

    internal static CuotaPlanDesembolso Crear(
        Guid planDesembolsoProgramaId,
        int numeroCuota,
        DateOnly fechaProgramada,
        decimal monto,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
    {
        var fechaUtc = fechaCreacion.ToUniversalTime();

        return new CuotaPlanDesembolso(
            UuidV7.Nuevo(fechaUtc),
            planDesembolsoProgramaId,
            numeroCuota,
            fechaProgramada,
            monto,
            fechaUtc,
            usuarioCreacionId);
    }

    internal void Actualizar(
        DateOnly fechaProgramada,
        decimal monto,
        Guid usuarioModificacionId,
        DateTimeOffset fechaModificacion)
    {
        FechaProgramada = fechaProgramada;
        Monto = monto;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion.ToUniversalTime());
    }
}
