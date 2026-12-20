using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Calendario.Eventos;

/// <summary>
/// Evento de dominio emitido al modificar o extender un periodo académico con trazabilidad antes/después (RF-35 / RF-38).
/// </summary>
public sealed record class PeriodoAcademicoActualizadoEvento : EventoDominio
{
    public PeriodoAcademicoActualizadoEvento(
        Guid periodoAcademicoId,
        SnapshotPeriodoAcademico estadoAntes,
        SnapshotPeriodoAcademico estadoDespues,
        string? motivo,
        Guid usuarioActorId,
        DateTimeOffset fechaUtc,
        int version,
        Guid? eventoId = null)
        : base(periodoAcademicoId, fechaUtc, eventoId)
    {
        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo académico es obligatorio.", nameof(periodoAcademicoId));
        }

        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        if (version < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "La versión debe ser positiva.");
        }

        ArgumentNullException.ThrowIfNull(estadoAntes);
        ArgumentNullException.ThrowIfNull(estadoDespues);

        PeriodoAcademicoId = periodoAcademicoId;
        EstadoAntes = estadoAntes;
        EstadoDespues = estadoDespues;
        Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        UsuarioActorId = usuarioActorId;
        FechaUtc = fechaUtc.ToUniversalTime();
        Version = version;
    }

    public Guid PeriodoAcademicoId { get; }

    public SnapshotPeriodoAcademico EstadoAntes { get; }

    public SnapshotPeriodoAcademico EstadoDespues { get; }

    public string? Motivo { get; }

    public Guid UsuarioActorId { get; }

    public DateTimeOffset FechaUtc { get; }

    public int Version { get; }
}
