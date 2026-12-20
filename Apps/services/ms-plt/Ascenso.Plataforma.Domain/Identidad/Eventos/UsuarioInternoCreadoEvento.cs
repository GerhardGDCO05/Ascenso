using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Domain.Identidad.Eventos;

/// <summary>
/// Evento de dominio emitido al registrar un nuevo usuario interno o enlace institucional.
/// No contiene contraseñas ni secretos de autenticación.
/// </summary>
public sealed record class UsuarioInternoCreadoEvento : EventoDominio
{
    public UsuarioInternoCreadoEvento(
        Guid usuarioId,
        Guid personaId,
        string emailLogin,
        string nombres,
        string apellidos,
        TipoUsuario tipoUsuario,
        EstadoUsuario estado,
        bool requiere2FA,
        IReadOnlyList<string> rolesCodigos,
        IReadOnlyList<Guid> programaIds,
        Guid actorId,
        DateTimeOffset fechaRegistroUtc,
        Guid? eventoId = null)
        : base(usuarioId, fechaRegistroUtc, eventoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emailLogin);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombres);
        ArgumentException.ThrowIfNullOrWhiteSpace(apellidos);
        ArgumentNullException.ThrowIfNull(rolesCodigos);
        ArgumentNullException.ThrowIfNull(programaIds);

        if (personaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la persona es obligatorio.", nameof(personaId));
        }

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        UsuarioId = usuarioId;
        PersonaId = personaId;
        EmailLogin = emailLogin;
        Nombres = nombres;
        Apellidos = apellidos;
        TipoUsuario = tipoUsuario;
        Estado = estado;
        Requiere2FA = requiere2FA;
        RolesCodigos = rolesCodigos.ToList().AsReadOnly();
        ProgramaIds = programaIds.ToList().AsReadOnly();
        ActorId = actorId;
        FechaRegistroUtc = fechaRegistroUtc.ToUniversalTime();
    }

    public Guid UsuarioId { get; }

    public Guid PersonaId { get; }

    public string EmailLogin { get; }

    public string Nombres { get; }

    public string Apellidos { get; }

    public TipoUsuario TipoUsuario { get; }

    public EstadoUsuario Estado { get; }

    public bool Requiere2FA { get; }

    public IReadOnlyList<string> RolesCodigos { get; }

    public IReadOnlyList<Guid> ProgramaIds { get; }

    public Guid ActorId { get; }

    public DateTimeOffset FechaRegistroUtc { get; }
}
