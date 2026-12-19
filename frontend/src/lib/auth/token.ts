export interface ClaimsAccesoAscenso {
  sub?: string;
  roles: string[];
  permissions: string[];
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

/**
 * Extrae `sub`, `roles` y `permissions` desde el payload del `access_token` JWT.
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
      sub: typeof payload.sub === "string" ? payload.sub : undefined,
      roles: Array.from(new Set([...rolesDirectos, ...rolesRealm])),
      permissions: normalizarArregloStrings(payload.permissions),
    };
  } catch {
    return { roles: [], permissions: [] };
  }
}
