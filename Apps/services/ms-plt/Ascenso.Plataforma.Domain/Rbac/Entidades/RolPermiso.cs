namespace Ascenso.Plataforma.Domain.Rbac.Entidades;

/// <summary>
/// Asociación inmutable entre un rol y un permiso atómico del catálogo.
/// </summary>
public sealed class RolPermiso
{
    private RolPermiso()
    {
    }

    internal RolPermiso(Guid rolId, Guid permisoId, string codigoPermiso, DateTimeOffset fechaAsignacionUtc)
    {
        if (rolId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del rol es obligatorio.", nameof(rolId));
        }

        if (permisoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del permiso es obligatorio.", nameof(permisoId));
        }

        if (string.IsNullOrWhiteSpace(codigoPermiso))
        {
            throw new ArgumentException("El código del permiso es obligatorio.", nameof(codigoPermiso));
        }

        if (fechaAsignacionUtc == default)
        {
            throw new ArgumentException("La fecha de asignación es obligatoria.", nameof(fechaAsignacionUtc));
        }

        RolId = rolId;
        PermisoId = permisoId;
        CodigoPermiso = codigoPermiso.Trim();
        FechaAsignacionUtc = fechaAsignacionUtc.ToUniversalTime();
    }

    public Guid RolId { get; private set; }

    public Guid PermisoId { get; private set; }

    public string CodigoPermiso { get; private set; } = string.Empty;

    public DateTimeOffset FechaAsignacionUtc { get; private set; }
}
