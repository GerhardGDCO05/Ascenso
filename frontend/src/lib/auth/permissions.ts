export interface ContextoAutorizacion {
  roles?: readonly string[];
  permissions?: readonly string[];
}

export function tienePermiso(
  permisos: readonly string[] | undefined,
  permisoRequerido: string,
): boolean {
  if (!permisos || permisos.length === 0 || !permisoRequerido) {
    return false;
  }

  return permisos.includes(permisoRequerido);
}

export function tieneAlgunPermiso(
  permisos: readonly string[] | undefined,
  permisosRequeridos: readonly string[],
): boolean {
  if (!permisos || permisos.length === 0 || permisosRequeridos.length === 0) {
    return false;
  }

  return permisosRequeridos.some((permiso) => permisos.includes(permiso));
}

export function tieneTodosLosPermisos(
  permisos: readonly string[] | undefined,
  permisosRequeridos: readonly string[],
): boolean {
  if (!permisos || permisosRequeridos.length === 0) {
    return false;
  }

  return permisosRequeridos.every((permiso) => permisos.includes(permiso));
}

export function tieneRol(
  roles: readonly string[] | undefined,
  rolRequerido: string,
): boolean {
  if (!roles || roles.length === 0 || !rolRequerido) {
    return false;
  }

  return roles.includes(rolRequerido);
}
