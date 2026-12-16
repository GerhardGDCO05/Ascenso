using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Identidad.Eventos;

/// <summary>
/// Evento de dominio emitido cuando cambian los roles o el alcance por programa de un usuario interno.
/// </summary>
public sealed record class UsuarioInternoRolesActualizadosEvento : EventoDominio
{
    public UsuarioInternoRolesActualizadosEvento(
        Guid usuarioId,
        string emailLogin,
        bool requiere2FA,
        int versionAgregado,
        IReadOnlyList<string> rolesAntes,
        IReadOnlyList<string> rolesDespues,
        IReadOnlyList<Guid> programasAntes,
        IReadOnlyList<Guid> programasDespues,
        bool requiereRevocacionSesiones,
        Guid actorId,
        DateTimeOffset fechaCambioUtc,
        Guid? eventoId = null)
        : base(usuarioId, fechaCambioUtc, eventoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emailLogin);
        ArgumentNullException.ThrowIfNull(rolesAntes);
        ArgumentNullException.ThrowIfNull(rolesDespues);
        ArgumentNullException.ThrowIfNull(programasAntes);
        ArgumentNullException.ThrowIfNull(programasDespues);

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        UsuarioId = usuarioId;
        EmailLogin = emailLogin;
        Requiere2FA = requiere2FA;
        VersionAgregado = versionAgregado;
        RolesAntes = rolesAntes.ToList().AsReadOnly();
        RolesDespues = rolesDespues.ToList().AsReadOnly();
        ProgramasAntes = programasAntes.ToList().AsReadOnly();
        ProgramasDespues = programasDespues.ToList().AsReadOnly();
        RequiereRevocacionSesiones = requiereRevocacionSesiones;
        ActorId = actorId;
        FechaCambioUtc = fechaCambioUtc.ToUniversalTime();
    }

    public Guid UsuarioId { get; }

    public string EmailLogin { get; }

    public bool Requiere2FA { get; }

    public int VersionAgregado { get; }

    public IReadOnlyList<string> RolesAntes { get; }

    public IReadOnlyList<string> RolesDespues { get; }

    public IReadOnlyList<Guid> ProgramasAntes { get; }

    public IReadOnlyList<Guid> ProgramasDespues { get; }

    public bool RequiereRevocacionSesiones { get; }

    public Guid ActorId { get; }

    public DateTimeOffset FechaCambioUtc { get; }
}
