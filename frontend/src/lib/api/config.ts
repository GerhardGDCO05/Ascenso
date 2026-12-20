export type MicroserviceKey = "prg" | "becas" | "postulaciones" | "plt" | "aud";

const ENV_POR_SERVICIO: Record<MicroserviceKey, string> = {
  prg: "MS_PRG_API_URL",
  becas: "MS_BECAS_API_URL",
  postulaciones: "MS_POSTULACIONES_API_URL",
  plt: "MS_PLT_API_URL",
  aud: "MS_AUD_API_URL",
};

const SERVICIOS_VALIDOS = new Set<string>(Object.keys(ENV_POR_SERVICIO));

export function esServicioValido(servicio: string): servicio is MicroserviceKey {
  return SERVICIOS_VALIDOS.has(servicio);
}

/**
 * Resuelve la URL base server-side de un microservicio permitido.
 * Retorna `null` si la variable de entorno correspondiente no está configurada.
 */
export function obtenerUrlBaseServicio(servicio: MicroserviceKey): string | null {
  const envKey = ENV_POR_SERVICIO[servicio];
  const raw = process.env[envKey]?.trim();
  if (!raw) {
    return null;
  }

  return raw.replace(/\/+$/, "");
}

export function obtenerNombreVariableServicio(servicio: MicroserviceKey): string {
  return ENV_POR_SERVICIO[servicio];
}
