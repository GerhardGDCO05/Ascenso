import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import type {
  ConsultaDetalleEquipoDto,
  EstadoConsultaActualizadoDto,
  MensajeConsultaDto,
} from "@/lib/api/ms-plt/types";
import { ApiProblemError } from "@/lib/api/problem-details";

export type EstadoConexionTiempoReal =
  | "conectando"
  | "en_vivo"
  | "reconectando"
  | "respaldo";

export interface OpcionesConexionConsultas {
  onMensajeRecibido: (mensaje: MensajeConsultaDto) => void;
  onEstadoConsultaActualizado: (evento: EstadoConsultaActualizadoDto) => void;
  onCambioEstadoConexion: (estado: EstadoConexionTiempoReal) => void;
  onReconnected?: () => void;
}

const EVENTO_MENSAJE_RECIBIDO = "MensajeRecibido";
const EVENTO_ESTADO_ACTUALIZADO = "EstadoConsultaActualizado";

export function obtenerUrlHubConsultas(): string {
  return process.env.NEXT_PUBLIC_MS_PLT_HUB_URL?.trim() || "";
}

async function obtenerTokenTiempoReal(): Promise<string> {
  const response = await fetch("/api/realtime/token", {
    method: "GET",
    cache: "no-store",
    credentials: "same-origin",
  });

  if (!response.ok) {
    throw new Error("No se pudo autenticar el canal de mensajería en tiempo real.");
  }

  const datos = (await response.json()) as { accessToken?: unknown };
  if (typeof datos.accessToken !== "string" || datos.accessToken.trim().length === 0) {
    throw new Error("La sesión no contiene una credencial válida para tiempo real.");
  }

  return datos.accessToken;
}

/**
 * Crea la conexión en tiempo real configurada con reconexión automática.
 * Si la variable de entorno pública no está definida, retorna `null` para operar
 * en modo respaldo REST sin romper la pantalla.
 */
export function crearConexionConsultasHub(
  opciones: OpcionesConexionConsultas,
): HubConnection | null {
  const urlHub = obtenerUrlHubConsultas();
  if (!urlHub) {
    opciones.onCambioEstadoConexion("respaldo");
    return null;
  }

  const connection = new HubConnectionBuilder()
    .withUrl(urlHub, {
      accessTokenFactory: obtenerTokenTiempoReal,
      withCredentials: true,
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.None)
    .build();

  connection.on(EVENTO_MENSAJE_RECIBIDO, (mensaje: MensajeConsultaDto) => {
    opciones.onMensajeRecibido(mensaje);
  });

  connection.on(EVENTO_ESTADO_ACTUALIZADO, (evento: EstadoConsultaActualizadoDto) => {
    opciones.onEstadoConsultaActualizado(evento);
  });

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

export function estaConexionActiva(connection: HubConnection | null): boolean {
  return connection !== null && connection.state === HubConnectionState.Connected;
}

export async function unirseAConsultaHub(
  connection: HubConnection,
  consultaId: string,
): Promise<void> {
  await connection.invoke("UnirseAConsulta", consultaId);
}

export async function salirDeConsultaHub(
  connection: HubConnection,
  consultaId: string,
): Promise<void> {
  await connection.invoke("SalirDeConsulta", consultaId);
}

export async function enviarMensajeHub(
  connection: HubConnection,
  consultaId: string,
  contenido: string,
): Promise<MensajeConsultaDto> {
  return connection.invoke<MensajeConsultaDto>("EnviarMensaje", consultaId, contenido);
}

export async function responderComoEquipoHub(
  connection: HubConnection,
  consultaId: string,
  contenido: string,
  versionEsperada?: number | null,
): Promise<MensajeConsultaDto> {
  return connection.invoke<MensajeConsultaDto>(
    "ResponderComoEquipo",
    consultaId,
    contenido,
    versionEsperada ?? null,
  );
}

export async function cerrarConsultaComoEquipoHub(
  connection: HubConnection,
  consultaId: string,
  versionEsperada?: number | null,
  notaInterna?: string | null,
): Promise<ConsultaDetalleEquipoDto> {
  return connection.invoke<ConsultaDetalleEquipoDto>(
    "CerrarConsultaComoEquipo",
    consultaId,
    versionEsperada ?? null,
    notaInterna ?? null,
  );
}

/**
 * Fusiona mensajes evitando duplicados por identificador y preservando
 * orden cronológico determinista (`fechaEnvioUtc`, luego `id`).
 */
export function fusionarMensajesSinDuplicados(
  actuales: readonly MensajeConsultaDto[],
  nuevos: readonly MensajeConsultaDto[],
): MensajeConsultaDto[] {
  const porId = new Map<string, MensajeConsultaDto>();

  for (const mensaje of actuales) {
    porId.set(mensaje.id, mensaje);
  }
  for (const mensaje of nuevos) {
    porId.set(mensaje.id, mensaje);
  }

  return Array.from(porId.values()).sort((a, b) => {
    const difFecha = new Date(a.fechaEnvioUtc).getTime() - new Date(b.fechaEnvioUtc).getTime();
    if (difFecha !== 0) {
      return difFecha;
    }
    return a.id.localeCompare(b.id);
  });
}

const CODIGOS_DOMINIO_HUB: Record<string, { status: number; detalle: string }> = {
  CONSULTA_CERRADA: {
    status: 409,
    detalle: "Esta consulta ya fue cerrada y no admite nuevos mensajes.",
  },
  CONSULTA_NO_ENCONTRADA: {
    status: 404,
    detalle: "No se encontró la consulta solicitada. Actualiza la bandeja para ver el estado actual.",
  },
  ACCESO_CONSULTA_DENEGADO: {
    status: 403,
    detalle: "No tienes permisos para acceder o responder esta consulta.",
  },
  CONCURRENCY_CONFLICT: {
    status: 409,
    detalle: "Otra persona actualizó esta consulta antes que tú. Actualiza la conversación para continuar.",
  },
  CONFLICTO_CONCURRENCIA: {
    status: 409,
    detalle: "Otra persona actualizó esta consulta antes que tú. Actualiza la conversación para continuar.",
  },
  SEGUNDO_FACTOR_REQUERIDO: {
    status: 403,
    detalle: "Esta acción requiere tener activa la verificación en dos pasos en tu cuenta.",
  },
  MENSAJE_CONSULTA_INVALIDO: {
    status: 400,
    detalle: "Revisa el contenido ingresado e intenta nuevamente.",
  },
  REFERENCIA_CONSULTA_NO_ENCONTRADA: {
    status: 404,
    detalle: "El expediente asociado a la consulta no se encontró.",
  },
};

/**
 * Extrae el código de dominio cuando el servidor lanza una excepción controlada en tiempo real.
 * Retorna `null` si se trata de un fallo de transporte/red que admite respaldo REST.
 */
export function convertirErrorHubAProblemError(error: unknown): ApiProblemError | null {
  if (!(error instanceof Error)) {
    return null;
  }

  const texto = error.message;
  for (const [codigo, info] of Object.entries(CODIGOS_DOMINIO_HUB)) {
    if (texto.includes(codigo)) {
      return new ApiProblemError({
        status: info.status,
        title: info.detalle,
        detail: info.detalle,
        codigo,
      });
    }
  }

  return null;
}
