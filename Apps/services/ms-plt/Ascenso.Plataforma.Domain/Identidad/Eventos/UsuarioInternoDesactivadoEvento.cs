using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Identidad.Eventos;

/// <summary>
/// Evento de dominio emitido cuando un usuario interno es desactivado lógicamente con revocación de acceso.
/// </summary>
public sealed record class UsuarioInternoDesactivadoEvento : EventoDominio
{
    public UsuarioInternoDesactivadoEvento(
        Guid usuarioId,
        string? keycloakSubjectId,
        string emailLogin,
        string? motivo,
        int versionAgregado,
        Guid actorId,
        DateTimeOffset fechaDesactivacionUtc,
        Guid? eventoId = null)
        : base(usuarioId, fechaDesactivacionUtc, eventoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emailLogin);

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        UsuarioId = usuarioId;
        KeycloakSubjectId = keycloakSubjectId;
        EmailLogin = emailLogin;
        Motivo = motivo;
        VersionAgregado = versionAgregado;
        ActorId = actorId;
        FechaDesactivacionUtc = fechaDesactivacionUtc.ToUniversalTime();
    }

    public Guid UsuarioId { get; }

    public string? KeycloakSubjectId { get; }

    public string EmailLogin { get; }

    public string? Motivo { get; }

    public int VersionAgregado { get; }

    public Guid ActorId { get; }

    public DateTimeOffset FechaDesactivacionUtc { get; }
}
