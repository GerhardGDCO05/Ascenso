export const ROLES_EXTERNOS_PORTAL = new Set(["POSTULANTE", "BECARIO"]);

/**
 * Permisos propios de roles externos (POSTULANTE / BECARIO) según CatalogoRbacSistema.
 * Incluye tanto la forma singular oficial (`consentimiento:gestionar_propio`) como la
 * variante heredada en plural para compatibilidad con fixtures locales.
 */
export const PERMISOS_SOLO_EXTERNOS = new Set([
  "convocatorias:leer",
  "programas:leer",
  "postulaciones:crear",
  "postulaciones:leer_propias",
  "historial:leer_propio",
  "consentimiento:gestionar_propio",
  "consentimientos:gestionar_propio",
  "mensajeria:atender_becas",
]);

export const ROLES_PANEL_BECAS = [
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
  "ADMIN_FINANCIERO",
  "AUDITOR_INTERNO",
  "AUDITOR_EXTERNO",
  "ENLACE_UNIVERSIDAD",
] as const;

export const ROLES_MODULOS_PRG_INTERNOS = [
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
  "ADMIN_FINANCIERO",
  "AUDITOR_INTERNO",
  "AUDITOR_EXTERNO",
] as const;

export const ROLES_ESCRITURA_DONANTES = [
  "ADMIN_FINANCIERO",
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
] as const;

export const ROLES_ESCRITURA_UNIVERSIDADES = [
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
] as const;

export const ROLES_CIERRE_PRESUPUESTO = [
  "ADMIN_FINANCIERO",
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
] as const;

export const ROLES_GENERAR_REPORTES_BECAS = [
  "ADMIN_FINANCIERO",
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
] as const;

export function normalizarRoles(roles: readonly string[] | undefined): string[] {
  if (!roles || roles.length === 0) {
    return [];
  }
  return roles.map((rol) => rol.trim().toUpperCase()).filter(Boolean);
}

export function tieneAlgunRolNormalizado(
  roles: readonly string[] | undefined,
  objetivos: readonly string[],
): boolean {
  const normalizados = normalizarRoles(roles);
  if (normalizados.length === 0 || objetivos.length === 0) {
    return false;
  }
  const conjunto = new Set(objetivos.map((rol) => rol.trim().toUpperCase()));
  return normalizados.some((rol) => conjunto.has(rol));
}

export function esBecarioEnRoles(rolesFuncionales: readonly string[] | undefined): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ["BECARIO"]);
}

export function esPostulanteEnRoles(rolesFuncionales: readonly string[] | undefined): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ["POSTULANTE"]);
}

export function esSesionExclusivamenteExterna(
  rolesFuncionales: readonly string[] | undefined,
  permissions: readonly string[] | undefined = [],
): boolean {
  const normalizados = normalizarRoles(rolesFuncionales);
  if (normalizados.length === 0) {
    return false;
  }

  const todosExternos = normalizados.every((rol) => ROLES_EXTERNOS_PORTAL.has(rol));
  if (!todosExternos) {
    return false;
  }

  const listaPermisos = permissions ?? [];
  return listaPermisos.every((permiso) => PERMISOS_SOLO_EXTERNOS.has(permiso));
}

export function resolverRutaInicioExterna(
  rolesFuncionales: readonly string[] | undefined,
): "/mis-becas" | "/convocatorias-abiertas" {
  return esBecarioEnRoles(rolesFuncionales) ? "/mis-becas" : "/convocatorias-abiertas";
}

function coincidePrefijoRuta(pathname: string, prefijo: string): boolean {
  return pathname === prefijo || pathname.startsWith(`${prefijo}/`);
}

/**
 * Resuelve el destino limpio dentro del Portal del Postulante cuando un usuario
 * exclusivamente externo (POSTULANTE / BECARIO) intenta abrir una ruta interna.
 * Mantiene /becas/* 100% sellado para equipo interno (Opción B).
 */
export function resolverRedireccionRutaInternaParaExterno(
  pathname: string,
  search: string,
  rolesFuncionales: readonly string[] | undefined,
): string {
  const query = search && search.startsWith("?") ? search : search ? `?${search}` : "";

  if (coincidePrefijoRuta(pathname, "/becas/ofertas")) {
    return `/mis-ofertas${query}`;
  }

  if (coincidePrefijoRuta(pathname, "/becas")) {
    return `/mis-becas${query}`;
  }

  return resolverRutaInicioExterna(rolesFuncionales);
}

export function puedeVerPanelBecas(rolesFuncionales: readonly string[] | undefined): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_PANEL_BECAS);
}

export function puedeVerModulosPrgInternos(
  rolesFuncionales: readonly string[] | undefined,
): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_MODULOS_PRG_INTERNOS);
}

export function puedeGestionarDonantes(
  rolesFuncionales: readonly string[] | undefined,
): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_ESCRITURA_DONANTES);
}

export function puedeGestionarUniversidades(
  rolesFuncionales: readonly string[] | undefined,
): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_ESCRITURA_UNIVERSIDADES);
}

export function puedeCerrarPeriodoPresupuesto(
  rolesFuncionales: readonly string[] | undefined,
): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_CIERRE_PRESUPUESTO);
}

export function puedeGenerarReporteBecas(
  rolesFuncionales: readonly string[] | undefined,
): boolean {
  return tieneAlgunRolNormalizado(rolesFuncionales, ROLES_GENERAR_REPORTES_BECAS);
}

const RUTAS_SOLO_PORTAL_EXTERNO = [
  "/mi-perfil",
  "/convocatorias-abiertas",
  "/mis-postulaciones",
  "/mis-ofertas",
  "/mis-becas",
] as const;

const RUTAS_PRG_FINANCIERAS_INTERNAS = [
  "/donantes",
  "/universidades",
  "/presupuesto",
] as const;

const ROLES_GESTION_BECAS_COMPLETA = [
  "COORDINADOR_PROGRAMA",
  "DIRECCION",
  "ADMIN_FINANCIERO",
  "AUDITOR_INTERNO",
  "AUDITOR_EXTERNO",
] as const;

/**
 * Evalúa si un usuario interno (no exclusivamente externo) intenta acceder por URL
 * a una ruta que no corresponde a su rol/permisos. Devuelve la ruta de redirección
 * o `null` si el acceso está permitido.
 */
export function evaluarAccesoRutaInternaPorRol(
  pathname: string,
  rolesFuncionales: readonly string[] | undefined,
  permisos: readonly string[] | undefined,
  fallbackInterno: string,
): string | null {
  const roles = normalizarRoles(rolesFuncionales);
  const listaPermisos = permisos ?? [];
  const tieneRolExterno = esPostulanteEnRoles(roles) || esBecarioEnRoles(roles);

  // 1. Rutas exclusivas del Portal del Postulante bloqueadas para usuarios puramente internos
  if (
    !tieneRolExterno &&
    RUTAS_SOLO_PORTAL_EXTERNO.some((ruta) => coincidePrefijoRuta(pathname, ruta))
  ) {
    return fallbackInterno;
  }

  // 2. Donantes, Universidades y Presupuesto: bloqueados para MIEMBRO_COMITE / ENLACE_UNIVERSIDAD
  if (
    roles.length > 0 &&
    RUTAS_PRG_FINANCIERAS_INTERNAS.some((ruta) => coincidePrefijoRuta(pathname, ruta)) &&
    !puedeVerModulosPrgInternos(roles)
  ) {
    return fallbackInterno;
  }

  // 3. Panel y secciones de /becas/*: bloqueados para MIEMBRO_COMITE; ENLACE_UNIVERSIDAD solo /becas/reportes
  if (roles.length > 0 && coincidePrefijoRuta(pathname, "/becas")) {
    if (!puedeVerPanelBecas(roles)) {
      return fallbackInterno;
    }

    const soloEnlaceUniversidad =
      tieneAlgunRolNormalizado(roles, ["ENLACE_UNIVERSIDAD"]) &&
      !tieneAlgunRolNormalizado(roles, ROLES_GESTION_BECAS_COMPLETA);

    if (soloEnlaceUniversidad && !coincidePrefijoRuta(pathname, "/becas/reportes")) {
      return "/becas/reportes";
    }
  }

  // 4. Consultas: requiere rol externo o permiso de mensajería
  if (
    !tieneRolExterno &&
    coincidePrefijoRuta(pathname, "/consultas") &&
    listaPermisos.length > 0 &&
    !listaPermisos.includes("mensajeria:atender_postulaciones") &&
    !listaPermisos.includes("mensajeria:atender_becas")
  ) {
    return fallbackInterno;
  }

  return null;
}

export function puedeVerReporteFinanciero(
  roles: readonly string[] | undefined,
  permisos: readonly string[] | undefined,
): boolean {
  return !!permisos?.includes("programas:leer") &&
    tieneAlgunRolNormalizado(roles, ["DIRECCION", "ADMIN_FINANCIERO", "COORDINADOR_PROGRAMA"]);
}
