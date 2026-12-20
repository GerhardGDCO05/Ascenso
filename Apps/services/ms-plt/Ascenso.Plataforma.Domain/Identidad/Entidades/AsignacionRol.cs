using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Agregados;

namespace Ascenso.Plataforma.Domain.Identidad.Entidades;

/// <summary>
/// Vincula un usuario con un rol específico indicando si aplica de manera global o acotada a un programa.
/// </summary>
public sealed class AsignacionRol
{
    private AsignacionRol()
    {
    }

    private AsignacionRol(
        Guid id,
        Guid usuarioId,
        Guid rolId,
        string codigoRol,
        AlcanceRol alcance,
        Guid? programaBecaId,
        DateTimeOffset fechaAsignacionUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la asignación es obligatorio.", nameof(id));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (rolId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del rol es obligatorio.", nameof(rolId));
        }

        if (string.IsNullOrWhiteSpace(codigoRol))
        {
            throw new ArgumentException("El código del rol es obligatorio.", nameof(codigoRol));
        }

        if (fechaAsignacionUtc == default)
        {
            throw new ArgumentException("La fecha de asignación es obligatoria.", nameof(fechaAsignacionUtc));
        }

        if (alcance == AlcanceRol.Programa && (!programaBecaId.HasValue || programaBecaId.Value == Guid.Empty))
        {
            throw new ArgumentException("El programa de beca es obligatorio cuando el alcance es por programa.", nameof(programaBecaId));
        }

        if (alcance == AlcanceRol.Global && programaBecaId.HasValue)
        {
            throw new ArgumentException("Una asignación global no debe tener programa específico.", nameof(programaBecaId));
        }

        Id = id;
        UsuarioId = usuarioId;
        RolId = rolId;
        CodigoRol = codigoRol.Trim();
        Alcance = alcance;
        ProgramaBecaId = programaBecaId;
        FechaAsignacionUtc = fechaAsignacionUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid UsuarioId { get; private set; }

    public Guid RolId { get; private set; }

    public string CodigoRol { get; private set; } = string.Empty;

    public AlcanceRol Alcance { get; private set; }

    public Guid? ProgramaBecaId { get; private set; }

    public DateTimeOffset FechaAsignacionUtc { get; private set; }

    internal static AsignacionRol CrearGlobal(
        Guid id,
        Guid usuarioId,
        Rol rol,
        DateTimeOffset fechaAsignacionUtc)
    {
        ArgumentNullException.ThrowIfNull(rol);
        return new AsignacionRol(id, usuarioId, rol.Id, rol.Codigo, AlcanceRol.Global, null, fechaAsignacionUtc);
    }

    internal static AsignacionRol CrearPorPrograma(
        Guid id,
        Guid usuarioId,
        Rol rol,
        Guid programaBecaId,
        DateTimeOffset fechaAsignacionUtc)
    {
        ArgumentNullException.ThrowIfNull(rol);
        return new AsignacionRol(id, usuarioId, rol.Id, rol.Codigo, AlcanceRol.Programa, programaBecaId, fechaAsignacionUtc);
    }
}
