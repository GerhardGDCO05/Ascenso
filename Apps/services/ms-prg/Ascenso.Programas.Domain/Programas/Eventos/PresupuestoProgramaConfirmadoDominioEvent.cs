using Ascenso.Programas.Domain.Comun;

namespace Ascenso.Programas.Domain.Programas.Eventos;

/// <summary>
/// Evento de dominio emitido cuando una reserva presupuestaria se confirma o activa,
/// reportando el presupuesto ejecutado real, el comprometido en becas activas y los cupos ocupados.
/// </summary>
public sealed record class PresupuestoProgramaConfirmadoDominioEvent : EventoDominio
{
    public const int VersionContrato = 1;

    public PresupuestoProgramaConfirmadoDominioEvent(
        Guid programaBecaId,
        Guid reservaId,
        Guid referenciaExternaId,
        string periodoAcademicoId,
        decimal montoConfirmado,
        decimal presupuestoEjecutadoResultante,
        decimal comprometidoBecasActivasResultante,
        decimal presupuestoDisponibleResultante,
        string estadoReserva,
        int cuposOcupadosResultantes,
        Guid correlacionId,
        DateTimeOffset ocurridoEn,
        int version = VersionContrato)
        : base(correlacionId, ocurridoEn)
    {
        ProgramaBecaId = programaBecaId;
        ReservaId = reservaId;
        ReferenciaExternaId = referenciaExternaId;
        PeriodoAcademicoId = periodoAcademicoId;
        MontoConfirmado = montoConfirmado;
        PresupuestoEjecutadoResultante = presupuestoEjecutadoResultante;
        ComprometidoBecasActivasResultante = comprometidoBecasActivasResultante;
        PresupuestoDisponibleResultante = presupuestoDisponibleResultante;
        EstadoReserva = estadoReserva;
        CuposOcupadosResultantes = cuposOcupadosResultantes;
        Version = version;
    }

    public Guid ProgramaBecaId { get; }

    public Guid ReservaId { get; }

    public Guid ReferenciaExternaId { get; }

    public string PeriodoAcademicoId { get; }

    public decimal MontoConfirmado { get; }

    public decimal PresupuestoEjecutadoResultante { get; }

    public decimal ComprometidoBecasActivasResultante { get; }

    public decimal PresupuestoDisponibleResultante { get; }

    public string EstadoReserva { get; }

    public int CuposOcupadosResultantes { get; }

    public int Version { get; }
}
