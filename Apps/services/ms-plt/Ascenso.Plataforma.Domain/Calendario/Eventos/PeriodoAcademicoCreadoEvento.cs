using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Calendario.Eventos;

/// <summary>
/// Evento de dominio emitido al registrar un nuevo periodo académico en estado PROGRAMADO (RF-38).
/// </summary>
public sealed record class PeriodoAcademicoCreadoEvento : EventoDominio
{
    public PeriodoAcademicoCreadoEvento(
        Guid periodoAcademicoId,
        string codigo,
        string nombre,
        int ordenSecuencia,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        EstadoPeriodo estado,
        bool esActual,
        Guid usuarioActorId,
        DateTimeOffset fechaUtc,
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

        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El código del periodo académico es obligatorio.", nameof(codigo));
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre del periodo académico es obligatorio.", nameof(nombre));
        }

        if (ordenSecuencia < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(ordenSecuencia), "El orden de secuencia debe ser positivo.");
        }

        PeriodoAcademicoId = periodoAcademicoId;
        Codigo = codigo;
        Nombre = nombre;
        OrdenSecuencia = ordenSecuencia;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
        Estado = estado;
        EsActual = esActual;
        UsuarioActorId = usuarioActorId;
        FechaUtc = fechaUtc.ToUniversalTime();
    }

    public Guid PeriodoAcademicoId { get; }

    public string Codigo { get; }

    public string Nombre { get; }

    public int OrdenSecuencia { get; }

    public DateOnly FechaInicio { get; }

    public DateOnly FechaFin { get; }

    public EstadoPeriodo Estado { get; }

    public bool EsActual { get; }

    public Guid UsuarioActorId { get; }

    public DateTimeOffset FechaUtc { get; }
}
