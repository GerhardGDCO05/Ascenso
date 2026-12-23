using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Entidades;

/// <summary>
/// Registro inmutable de una transición de estado de una <see cref="Agregados.Postulacion"/>
/// para trazabilidad y auditoría (RF-04 / RF-35).
/// </summary>
public sealed class HistorialEstadoPostulacion : EntidadInmutable
{
    private HistorialEstadoPostulacion()
    {
    }

    private HistorialEstadoPostulacion(
        Guid id,
        Guid postulacionId,
        EstadoPostulacion estadoAnterior,
        EstadoPostulacion estadoNuevo,
        string motivo,
        Guid usuarioActorId,
        Guid correlacionId,
        DateTimeOffset fechaCambioUtc)
        : base(id, fechaCambioUtc, usuarioActorId, correlacionId)
    {
        PostulacionId = postulacionId;
        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        Motivo = motivo;
    }

    public Guid PostulacionId { get; private set; }

    public EstadoPostulacion EstadoAnterior { get; private set; }

    public EstadoPostulacion EstadoNuevo { get; private set; }

    public string Motivo { get; private set; } = string.Empty;

    public DateTimeOffset FechaCambio => FechaCreacion;

    internal static HistorialEstadoPostulacion Crear(
        Guid postulacionId,
        EstadoPostulacion estadoAnterior,
        EstadoPostulacion estadoNuevo,
        string motivo,
        Guid usuarioActorId,
        DateTimeOffset fechaCambio,
        Guid? correlacionId = null)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la postulación es obligatorio.", nameof(postulacionId));
        }

        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        var motivoLimpio = motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(motivoLimpio))
        {
            throw new ArgumentException("El motivo del cambio de estado es obligatorio.", nameof(motivo));
        }

        var correlacionEfectiva = correlacionId is { } id && id != Guid.Empty
            ? id
            : postulacionId;
        var fechaUtc = fechaCambio.ToUniversalTime();

        return new HistorialEstadoPostulacion(
            UuidV7.Nuevo(fechaUtc),
            postulacionId,
            estadoAnterior,
            estadoNuevo,
            motivoLimpio,
            usuarioActorId,
            correlacionEfectiva,
            fechaUtc);
    }
}
