using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Rbac.Eventos;

/// <summary>
/// Evento de dominio inmutable que registra toda creación, actualización o eliminación de un rol
/// y su matriz de permisos atómicos para trazabilidad en auditoría (RF-35).
/// </summary>
public sealed record class RolPermisosActualizadoEvento : EventoDominio
{
    public const string OperacionCreado = "CREADO";
    public const string OperacionActualizado = "ACTUALIZADO";
    public const string OperacionEliminado = "ELIMINADO";

    public RolPermisosActualizadoEvento(
        Guid rolId,
        string codigoRol,
        string nombreRol,
        string tipoOperacion,
        Guid actorId,
        int versionAgregado,
        IReadOnlyList<string> permisosAntes,
        IReadOnlyList<string> permisosDespues,
        IReadOnlyList<string> permisosAgregados,
        IReadOnlyList<string> permisosRevocados,
        bool requiereRevocacionSesiones,
        DateTimeOffset fechaCambio,
        Guid? eventoId = null)
        : base(rolId, fechaCambio, eventoId)
    {
        if (rolId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del rol es obligatorio.", nameof(rolId));
        }

        if (string.IsNullOrWhiteSpace(codigoRol))
        {
            throw new ArgumentException("El código del rol es obligatorio.", nameof(codigoRol));
        }

        if (string.IsNullOrWhiteSpace(nombreRol))
        {
            throw new ArgumentException("El nombre del rol es obligatorio.", nameof(nombreRol));
        }

        if (string.IsNullOrWhiteSpace(tipoOperacion))
        {
            throw new ArgumentException("El tipo de operación es obligatorio.", nameof(tipoOperacion));
        }

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        ArgumentNullException.ThrowIfNull(permisosAntes);
        ArgumentNullException.ThrowIfNull(permisosDespues);
        ArgumentNullException.ThrowIfNull(permisosAgregados);
        ArgumentNullException.ThrowIfNull(permisosRevocados);

        RolId = rolId;
        CodigoRol = codigoRol;
        NombreRol = nombreRol;
        TipoOperacion = tipoOperacion;
        ActorId = actorId;
        VersionAgregado = versionAgregado;
        PermisosAntes = permisosAntes.ToList().AsReadOnly();
        PermisosDespues = permisosDespues.ToList().AsReadOnly();
        PermisosAgregados = permisosAgregados.ToList().AsReadOnly();
        PermisosRevocados = permisosRevocados.ToList().AsReadOnly();
        RequiereRevocacionSesiones = requiereRevocacionSesiones;
        FechaCambio = fechaCambio.ToUniversalTime();
    }

    public Guid RolId { get; }

    public string CodigoRol { get; }

    public string NombreRol { get; }

    public string TipoOperacion { get; }

    public Guid ActorId { get; }

    public int VersionAgregado { get; }

    public IReadOnlyList<string> PermisosAntes { get; }

    public IReadOnlyList<string> PermisosDespues { get; }

    public IReadOnlyList<string> PermisosAgregados { get; }

    public IReadOnlyList<string> PermisosRevocados { get; }

    public bool RequiereRevocacionSesiones { get; }

    public DateTimeOffset FechaCambio { get; }
}
