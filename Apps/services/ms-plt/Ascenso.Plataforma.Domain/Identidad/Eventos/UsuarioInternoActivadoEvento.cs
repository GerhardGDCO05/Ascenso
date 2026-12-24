using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Domain.Identidad.Eventos;

/// <summary>
/// Evento de dominio emitido cuando una cuenta interna es activada o reactivada.
/// </summary>
public sealed record class UsuarioInternoActivadoEvento : EventoDominio
{
    public UsuarioInternoActivadoEvento(
        Guid usuarioId,
        string? keycloakSubjectId,
        string emailLogin,
        EstadoUsuario estadoAnterior,
        int versionAgregado,
        Guid actorId,
        DateTimeOffset fechaActivacionUtc,
        Guid? eventoId = null)
        : base(usuarioId, fechaActivacionUtc, eventoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emailLogin);

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        UsuarioId = usuarioId;
        KeycloakSubjectId = keycloakSubjectId;
        EmailLogin = emailLogin;
        EstadoAnterior = estadoAnterior;
        VersionAgregado = versionAgregado;
        ActorId = actorId;
        FechaActivacionUtc = fechaActivacionUtc.ToUniversalTime();
    }

    public Guid UsuarioId { get; }

    public string? KeycloakSubjectId { get; }

    public string EmailLogin { get; }

    public EstadoUsuario EstadoAnterior { get; }

    public int VersionAgregado { get; }

    public Guid ActorId { get; }

    public DateTimeOffset FechaActivacionUtc { get; }
}
