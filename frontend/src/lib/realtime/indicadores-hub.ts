import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import type { IndicadorDireccionActualizadoNotificacion } from "@/lib/api/ms-aud/types";

export type EstadoConexionIndicadores =
  | "conectando"
  | "en_vivo"
  | "reconectando"
  | "respaldo";

export interface OpcionesConexionIndicadores {
  onIndicadoresActualizados: (notificacion: IndicadorDireccionActualizadoNotificacion) => void;
  onCambioEstadoConexion: (estado: EstadoConexionIndicadores) => void;
  onReconnected?: () => void;
}

export const EVENTO_INDICADORES_ACTUALIZADOS = "IndicadoresDireccionActualizados";

const INTERVALOS_RECONEXION_MS = [0, 2000, 5000, 10000, 30000];

export function obtenerUrlHubIndicadores(): string {
  return process.env.NEXT_PUBLIC_MS_AUD_HUB_URL?.trim() || "";
}

async function obtenerTokenTiempoReal(): Promise<string> {
  const response = await fetch("/api/realtime/token", {
    method: "GET",
    cache: "no-store",
    credentials: "same-origin",
  });

  if (!response.ok) {
    throw new Error("No se pudo autenticar el canal de actualización en vivo.");
  }

  const datos = (await response.json()) as { accessToken?: unknown };
  if (typeof datos.accessToken !== "string" || datos.accessToken.trim().length === 0) {
    throw new Error("La sesión no contiene una credencial válida para actualización en vivo.");
  }

  return datos.accessToken;
}

/**
 * Crea la conexión en tiempo real del panel de indicadores con reconexión automática.
 * Si la URL pública no está configurada, notifica modo `"respaldo"` y retorna `null`
 * para operar silenciosamente mediante refresco periódico sin interrumpir la pantalla.
 */
export function crearConexionIndicadoresHub(
  opciones: OpcionesConexionIndicadores,
): HubConnection | null {
  const urlHub = obtenerUrlHubIndicadores();
  if (!urlHub) {
    opciones.onCambioEstadoConexion("respaldo");
    return null;
  }

  const connection = new HubConnectionBuilder()
    .withUrl(urlHub, {
      accessTokenFactory: obtenerTokenTiempoReal,
      withCredentials: true,
    })
    .withAutomaticReconnect(INTERVALOS_RECONEXION_MS)
    .configureLogging(LogLevel.None)
    .build();

  connection.on(
    EVENTO_INDICADORES_ACTUALIZADOS,
    (notificacion: IndicadorDireccionActualizadoNotificacion) => {
      opciones.onIndicadoresActualizados(notificacion);
    },
  );

  connection.onreconnecting(() => {
    opciones.onCambioEstadoConexion("reconectando");
  });

  connection.onreconnected(() => {
    opciones.onCambioEstadoConexion("en_vivo");
    opciones.onReconnected?.();
  });

  connection.onclose(() => {
    opciones.onCambioEstadoConexion("respaldo");
  });

  return connection;
}

/**
 * Inicia la conexión en tiempo real degradando limpiamente a modo `"respaldo"` ante
 * cualquier fallo de red, negociación o disponibilidad sin lanzar errores intrusivos.
 */
export async function iniciarConexionIndicadoresHub(
  connection: HubConnection | null,
  onCambioEstadoConexion: (estado: EstadoConexionIndicadores) => void,
  estaActivo?: () => boolean,
): Promise<boolean> {
  if (!connection) {
    onCambioEstadoConexion("respaldo");
    return false;
  }

  onCambioEstadoConexion("conectando");

  try {
    await connection.start();

    if (estaActivo && !estaActivo()) {
      await detenerConexionIndicadoresHub(connection);
      return false;
    }

    onCambioEstadoConexion("en_vivo");
    return true;
  } catch {
    if (!estaActivo || estaActivo()) {
      onCambioEstadoConexion("respaldo");
    }
    return false;
  }
}

export async function detenerConexionIndicadoresHub(
  connection: HubConnection | null,
): Promise<void> {
  if (!connection) {
    return;
  }

  try {
    await connection.stop();
  } catch {
    // Cierre silencioso al desmontar o cancelar la vista.
  }
}

export function estaConexionIndicadoresActiva(connection: HubConnection | null): boolean {
  return connection !== null && connection.state === HubConnectionState.Connected;
}
