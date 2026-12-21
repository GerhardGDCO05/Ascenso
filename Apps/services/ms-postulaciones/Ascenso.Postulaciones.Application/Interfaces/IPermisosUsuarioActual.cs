namespace Ascenso.Postulaciones.Application.Interfaces;

/// <summary>
/// Puerto ISP para consultar los permisos atómicos PBAC asignados al usuario autenticado actual.
/// </summary>
public interface IPermisosUsuarioActual
{
    bool TienePermiso(string permiso);
}
