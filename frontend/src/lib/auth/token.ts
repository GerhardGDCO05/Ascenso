export interface ClaimsAccesoAscenso {
  sub?: string;
  preferredUsername?: string;
  name?: string;
  email?: string;
  roles: string[];
  permissions: string[];
}

const ROLES_TECNICOS = new Set(["exige_2fa", "offline_access", "uma_authorization"]);

const ETIQUETAS_ROLES: Record<string, string> = {
  ADMINISTRADOR_SISTEMA: "Administrador del Sistema",
  DIRECTOR_BECAS: "Director de Becas",
  DIRECCION: "Dirección",
  COORDINADOR_PROGRAMA: "Coordinador de Programa",
  MIEMBRO_COMITE: "Miembro del Comité",
  ADMIN_FINANCIERO: "Administrador Financiero",
  AUDITOR_INTERNO: "Auditor Interno",
  AUDITOR_EXTERNO: "Auditor Externo",
  ENLACE_UNIVERSIDAD: "Enlace Universitario",
  ANALISTA_EVALUADOR: "Analista Evaluador",
  AUDITOR_LECTURA: "Auditor",
  POSTULANTE: "Postulante",
  BECARIO: "Becario",
};

/**
 * Filtra roles técnicos o marcadores de Keycloak para dejar únicamente los roles funcionales del dominio.
 */
export function obtenerRolesFuncionales(roles: string[]): string[] {
  return roles.filter((rol) => {
    const normalizado = rol.trim().toLowerCase();
    if (!normalizado) {
      return false;
    }
    return !ROLES_TECNICOS.has(normalizado) && !normalizado.startsWith("default-roles-");
  });
}

/**
 * Retorna el primer rol funcional asignado al usuario, o `null` si no posee ninguno.
 */
export function obtenerRolFuncionalPrincipal(roles: string[]): string | null {
  return obtenerRolesFuncionales(roles)[0] ?? null;
}

/**
 * Traduce un identificador técnico de rol (ej. `COORDINADOR_PROGRAMA`) a un nombre legible del dominio.
 */
export function formatearNombreRol(rol: string): string {
  const clave = rol.trim().toUpperCase();
  if (ETIQUETAS_ROLES[clave]) {
    return ETIQUETAS_ROLES[clave];
  }

  return rol
    .trim()
    .split(/[_-\s]+/)
    .filter(Boolean)
    .map((segmento) => segmento.charAt(0).toUpperCase() + segmento.slice(1).toLowerCase())
    .join(" ");
}

function decodificarBase64Url(segmento: string): string {
  const normalizado = segmento.replace(/-/g, "+").replace(/_/g, "/");
  const padding = (4 - (normalizado.length % 4)) % 4;
  const padded = normalizado + "=".repeat(padding);

  if (typeof Buffer !== "undefined") {
    return Buffer.from(padded, "base64").toString("utf-8");
  }

  const binario = atob(padded);
  const bytes = Uint8Array.from(binario, (caracter) => caracter.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

function normalizarArregloStrings(valor: unknown): string[] {
  if (!Array.isArray(valor)) {
    return [];
  }

  return valor.filter((item): item is string => typeof item === "string" && item.trim().length > 0);
}

function leerStringNoVacio(valor: unknown): string | undefined {
  return typeof valor === "string" && valor.trim().length > 0 ? valor.trim() : undefined;
}

/**
 * Extrae `sub`, datos básicos de identidad, `roles` y `permissions` desde el payload de un token JWT de Keycloak.
 * En `ascenso-realm.json`, el claim `permissions` se emite exclusivamente en el `access_token`.
 */
export function extraerClaimsDesdeAccessToken(accessToken?: string): ClaimsAccesoAscenso {
  if (!accessToken || typeof accessToken !== "string") {
    return { roles: [], permissions: [] };
  }

  const partes = accessToken.split(".");
  const payloadBase64 = partes[1];
  if (partes.length < 2 || !payloadBase64) {
    return { roles: [], permissions: [] };
  }

  try {
    const payload = JSON.parse(decodificarBase64Url(payloadBase64)) as Record<string, unknown>;
    const realmAccess = payload.realm_access as Record<string, unknown> | undefined;
    const rolesDirectos = normalizarArregloStrings(payload.roles);
    const rolesRealm = normalizarArregloStrings(realmAccess?.roles);

    return {
      sub: leerStringNoVacio(payload.sub),
      preferredUsername: leerStringNoVacio(payload.preferred_username),
      name: leerStringNoVacio(payload.name),
      email: leerStringNoVacio(payload.email),
      roles: Array.from(new Set([...rolesDirectos, ...rolesRealm])),
      permissions: normalizarArregloStrings(payload.permissions),
    };
  } catch {
    return { roles: [], permissions: [] };
  }
}
