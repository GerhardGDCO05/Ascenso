import { textoVisible } from "@/lib/presentacion";
import type { BadgeVariant } from "@/components/ui/badge";

const ETIQUETAS_ACCION: Record<string, string> = {
  APROBACION: "Aprobación",
  RECHAZO: "Rechazo",
  OTORGAMIENTO: "Otorgamiento",
  ACTIVACION: "Activación",
  SUSPENSION: "Suspensión",
  REANUDACION: "Reanudación",
  REVOCACION: "Revocación",
  RENOVACION: "Renovación",
  CIERRE_OFERTA: "Cierre de oferta",
};

const VARIANTES_ACCION: Record<string, BadgeVariant> = {
  APROBACION: "success",
  OTORGAMIENTO: "success",
  ACTIVACION: "success",
  REANUDACION: "info",
  RENOVACION: "info",
  RECHAZO: "danger",
  REVOCACION: "danger",
  SUSPENSION: "warning",
  CIERRE_OFERTA: "neutral",
};

/** Convierte un código técnico (`EN_REVISION`) en texto legible (`En revisión`). */
export function humanizarCodigo(codigo: string | null | undefined): string {
  if (!codigo) return "—";
  const texto = textoVisible(codigo, "Registro").replace(/[_-]+/g, " ").toLowerCase();
  return texto.charAt(0).toUpperCase() + texto.slice(1);
}

export function etiquetaAccion(tipoAccion: string): string {
  return ETIQUETAS_ACCION[tipoAccion?.toUpperCase()] ?? humanizarCodigo(tipoAccion);
}

export function varianteAccion(tipoAccion: string): BadgeVariant {
  return VARIANTES_ACCION[tipoAccion?.toUpperCase()] ?? "neutral";
}

const FORMATO_FECHA_HORA = new Intl.DateTimeFormat("es-VE", {
  dateStyle: "medium",
  timeStyle: "medium",
  timeZone: "America/Caracas",
});

export function formatearFechaHora(iso: string | null | undefined): string {
  if (!iso) return "—";
  const fecha = new Date(iso);
  return Number.isNaN(fecha.getTime()) ? "—" : FORMATO_FECHA_HORA.format(fecha);
}

/** Inicio del día en hora de Caracas (UTC-4) para el filtro `desde`. */
export function inicioDiaCaracas(fecha: string): string | undefined {
  return fecha ? `${fecha}T00:00:00-04:00` : undefined;
}

/** Fin del día en hora de Caracas (UTC-4) para el filtro `hasta`. */
export function finDiaCaracas(fecha: string): string | undefined {
  return fecha ? `${fecha}T23:59:59-04:00` : undefined;
}

/** Abrevia un hash o identificador largo para mostrarlo en tablas. */
export function abreviar(valor: string | null | undefined, inicio = 8, fin = 6): string {
  if (!valor) return "—";
  return valor.length <= inicio + fin + 1 ? valor : `${valor.slice(0, inicio)}…${valor.slice(-fin)}`;
}

/** Dispara la descarga de un archivo recibido del proxy BFF. */
export function descargarBlob(archivo: Blob, nombre: string): void {
  const url = URL.createObjectURL(archivo);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombre;
  document.body.appendChild(enlace);
  enlace.click();
  enlace.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/** Formatea un monto con su código ISO 4217; si el código no es válido, lo muestra al final. */
export function formatearMonto(monto: number, moneda: string): string {
  try {
    return new Intl.NumberFormat("es-VE", { style: "currency", currency: moneda, maximumFractionDigits: 2 }).format(monto);
  } catch {
    return `${monto.toLocaleString("es-VE")} ${moneda}`;
  }
}

// Código impreso en los documentos (VER- y 26 caracteres en base 32, con o sin guiones).
// Se sigue aceptando el UUID de las constancias generadas antes del cambio.
export const PATRON_CODIGO_VERIFICACION =
  /^(?:VER(?:[-\s]*[0-9A-Z]){26}|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;
