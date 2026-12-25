import type { BadgeVariant } from "@/components/ui/badge";
import type {
  EntidadTipoNotificacion,
  EstadoEnvioNotificacionCodigo,
  NotificacionDto,
  PrioridadNotificacionCodigo,
  TipoHitoNotificacionCodigo,
} from "@/lib/api/ms-plt/types";
import { ApiProblemError } from "@/lib/api/problem-details";

export const EVENTO_NOTIFICACIONES_ACTUALIZADAS = "ascenso:notificaciones-actualizadas";

export interface MetaBadgeNotificacion {
  label: string;
  variant: BadgeVariant;
}

export interface DestinoNotificacion {
  href: string;
  etiqueta: string;
}

const META_TIPO_HITO: Record<TipoHitoNotificacionCodigo, MetaBadgeNotificacion> = {
  ASIGNACION_COMITE: { label: "Asignación de comité", variant: "info" },
  RECORDATORIO_EVALUACION_COMITE: { label: "Recordatorio de evaluación", variant: "warning" },
  REPORTE_ACADEMICO_ENTREGADO: { label: "Reporte académico entregado", variant: "success" },
  ALERTA_REPORTE_ACADEMICO_TARDIO: { label: "Alerta de reporte tardío", variant: "danger" },
  EVALUACION_PERMANENCIA_INCUMPLIMIENTO: {
    label: "Incumplimiento de permanencia",
    variant: "danger",
  },
  CONSECUENCIA_PERMANENCIA_APLICADA: {
    label: "Consecuencia de permanencia",
    variant: "warning",
  },
};

const META_PRIORIDAD: Record<PrioridadNotificacionCodigo, MetaBadgeNotificacion> = {
  ALTA: { label: "Prioridad alta", variant: "danger" },
  NORMAL: { label: "Normal", variant: "neutral" },
};

const META_ESTADO_ENVIO: Record<EstadoEnvioNotificacionCodigo, MetaBadgeNotificacion> = {
  ENVIADA: { label: "Correo enviado", variant: "success" },
  PENDIENTE: { label: "Correo pendiente", variant: "warning" },
  FALLIDA: { label: "Correo no enviado", variant: "danger" },
};

const ETIQUETAS_ENTIDAD_TIPO: Record<EntidadTipoNotificacion, string> = {
  CONVOCATORIA: "Convocatoria",
  BECA: "Beca",
  REPORTE_ACADEMICO: "Reporte académico",
  EVALUACION_PERMANENCIA: "Evaluación de permanencia",
};

const ENTIDADES_CUBIERTAS_POR_HITO: Record<
  TipoHitoNotificacionCodigo,
  readonly EntidadTipoNotificacion[]
> = {
  ASIGNACION_COMITE: ["CONVOCATORIA"],
  RECORDATORIO_EVALUACION_COMITE: ["CONVOCATORIA"],
  REPORTE_ACADEMICO_ENTREGADO: ["REPORTE_ACADEMICO"],
  ALERTA_REPORTE_ACADEMICO_TARDIO: ["REPORTE_ACADEMICO"],
  EVALUACION_PERMANENCIA_INCUMPLIMIENTO: ["EVALUACION_PERMANENCIA", "BECA"],
  CONSECUENCIA_PERMANENCIA_APLICADA: ["EVALUACION_PERMANENCIA", "BECA"],
};

const REEMPLAZOS_CONSECUENCIAS_MENSAJE: Record<string, string> = {
  LLAMADO_ATENCION: "llamado de atención",
  SUSPENSION: "suspensión",
  REVOCACION: "revocación",
  SIN_DEFINIR: "por definir",
};

const UUID_REGEX = /\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b/gi;
const ENLACE_FINAL_REGEX =
  /\s*(?:Rúbrica de evaluación|Formulario de calificación):\s*(?:https?:\/\/|\/)\S+/gi;
const URL_EXTERNA_REGEX = /https?:\/\/\S+/gi;
const FECHA_ISO_EMBEBIDA_REGEX = /\b(\d{4})-(\d{2})-(\d{2})\b/g;
const TOKEN_CONSECUENCIA_REGEX = /\b(?:LLAMADO_ATENCION|SUSPENSION|REVOCACION|SIN_DEFINIR)\b/g;

const FORMATO_FECHA_CORTA_ES_VE = new Intl.DateTimeFormat("es-VE", {
  timeZone: "UTC",
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
});

function formatearFechaIsoEmbebida(
  coincidencia: string,
  anioStr: string,
  mesStr: string,
  diaStr: string,
): string {
  const anio = Number.parseInt(anioStr, 10);
  const mes = Number.parseInt(mesStr, 10);
  const dia = Number.parseInt(diaStr, 10);
  if (mes < 1 || mes > 12 || dia < 1 || dia > 31) {
    return coincidencia;
  }

  const fecha = new Date(Date.UTC(anio, mes - 1, dia));
  if (
    Number.isNaN(fecha.getTime()) ||
    fecha.getUTCFullYear() !== anio ||
    fecha.getUTCMonth() !== mes - 1 ||
    fecha.getUTCDate() !== dia
  ) {
    return coincidencia;
  }

  return FORMATO_FECHA_CORTA_ES_VE.format(fecha);
}

export function notificarActualizacionNotificaciones(): void {
  if (typeof window === "undefined") {
    return;
  }

  window.dispatchEvent(new CustomEvent(EVENTO_NOTIFICACIONES_ACTUALIZADAS));
}

export function esErrorSegundoFactorRequerido(error: unknown): boolean {
  return (
    error instanceof ApiProblemError &&
    error.status === 401 &&
    error.codigo?.trim().toUpperCase() === "SEGUNDO_FACTOR_REQUERIDO"
  );
}

export function obtenerMetaTipoHito(
  tipoHito: TipoHitoNotificacionCodigo | string,
): MetaBadgeNotificacion {
  const clave = tipoHito.trim().toUpperCase() as TipoHitoNotificacionCodigo;
  return META_TIPO_HITO[clave] ?? { label: "Notificación del sistema", variant: "neutral" };
}

export function obtenerMetaPrioridad(
  prioridad: PrioridadNotificacionCodigo | string,
): MetaBadgeNotificacion {
  const clave = prioridad.trim().toUpperCase() as PrioridadNotificacionCodigo;
  return META_PRIORIDAD[clave] ?? { label: "Normal", variant: "neutral" };
}

export function obtenerMetaEstadoEnvio(
  estadoEnvio: EstadoEnvioNotificacionCodigo | string,
): MetaBadgeNotificacion {
  const clave = estadoEnvio.trim().toUpperCase() as EstadoEnvioNotificacionCodigo;
  return META_ESTADO_ENVIO[clave] ?? { label: "Sin confirmar", variant: "neutral" };
}

export function obtenerEtiquetaEntidadTipo(
  entidadTipo: EntidadTipoNotificacion | string,
): string {
  const clave = entidadTipo.trim().toUpperCase() as EntidadTipoNotificacion;
  return ETIQUETAS_ENTIDAD_TIPO[clave] ?? "Seguimiento";
}

export function debeMostrarBadgeEntidad(
  tipoHito: TipoHitoNotificacionCodigo | string,
  entidadTipo: EntidadTipoNotificacion | string,
): boolean {
  const claveHito = tipoHito.trim().toUpperCase() as TipoHitoNotificacionCodigo;
  const claveEntidad = entidadTipo.trim().toUpperCase() as EntidadTipoNotificacion;
  const cubiertas = ENTIDADES_CUBIERTAS_POR_HITO[claveHito];
  if (!cubiertas) {
    return true;
  }
  return !cubiertas.includes(claveEntidad);
}

export function formatearFechaHoraCaracas(fechaIso?: string | null): string {
  if (!fechaIso) {
    return "—";
  }

  const fecha = new Date(fechaIso);
  if (Number.isNaN(fecha.getTime())) {
    return "—";
  }

  return new Intl.DateTimeFormat("es-VE", {
    timeZone: "America/Caracas",
    day: "2-digit",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  }).format(fecha);
}

/**
 * Limpia enlaces externos/relativos inexistentes, identificadores internos y tokens técnicos en el
 * cuerpo del mensaje y formatea fechas ISO embebidas para preservar lenguaje ubicuo legible.
 */
export function limpiarMensajeNotificacion(mensaje: string): string {
  return mensaje
    .replace(ENLACE_FINAL_REGEX, "")
    .replace(URL_EXTERNA_REGEX, "")
    .replace(UUID_REGEX, "")
    .replace(FECHA_ISO_EMBEBIDA_REGEX, formatearFechaIsoEmbebida)
    .replace(
      TOKEN_CONSECUENCIA_REGEX,
      (token) => REEMPLAZOS_CONSECUENCIAS_MENSAJE[token] ?? token.toLowerCase(),
    )
    .replace(/\s{2,}/g, " ")
    .replace(/\(\s+/g, "(")
    .replace(/\s+([.,;:)])/g, "$1")
    .trim();
}

/**
 * Resuelve de forma segura una ruta interna real del portal según el hito o tipo de entidad,
 * ignorando las URLs absolutas externas de `urlAccion` que no corresponden a rutas del portal.
 */
export function resolverDestinoNotificacion(
  notificacion: Pick<NotificacionDto, "tipoHito" | "entidadTipo">,
): DestinoNotificacion | null {
  switch (notificacion.tipoHito) {
    case "ASIGNACION_COMITE":
    case "RECORDATORIO_EVALUACION_COMITE":
      return { href: "/evaluaciones", etiqueta: "Ir a evaluaciones" };
    case "REPORTE_ACADEMICO_ENTREGADO":
    case "ALERTA_REPORTE_ACADEMICO_TARDIO":
      return { href: "/becas/reportes", etiqueta: "Ir a reportes académicos" };
    case "EVALUACION_PERMANENCIA_INCUMPLIMIENTO":
    case "CONSECUENCIA_PERMANENCIA_APLICADA":
      return { href: "/becas/otorgadas", etiqueta: "Ir a becas otorgadas" };
    default:
      break;
  }

  switch (notificacion.entidadTipo.trim().toUpperCase()) {
    case "CONVOCATORIA":
      return { href: "/comites", etiqueta: "Ir a comités" };
    case "REPORTE_ACADEMICO":
      return { href: "/becas/reportes", etiqueta: "Ir a reportes académicos" };
    case "BECA":
    case "EVALUACION_PERMANENCIA":
      return { href: "/becas/otorgadas", etiqueta: "Ir a becas otorgadas" };
    default:
      return null;
  }
}
