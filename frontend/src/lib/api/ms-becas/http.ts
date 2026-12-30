import { textoVisible } from "@/lib/presentacion";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface OpcionesComandoBeca {
  /** Clave estable por operación; si se omite se genera una nueva UUID. */
  idempotencyKey?: string;
  /** UUID de autorización OTP emitido por el servicio de plataforma. */
  autorizacionOtpId?: string;
}

export function generarClaveIdempotencia(): string {
  if (typeof crypto !== "undefined" && typeof crypto.randomUUID === "function") {
    return crypto.randomUUID();
  }

  return `becas-${Date.now()}-${Math.random().toString(36).slice(2, 12)}`;
}

/**
 * Construye los encabezados obligatorios de los comandos de becas:
 * `Idempotency-Key` y, cuando aplica, `X-Autorizacion-OTP-Id`.
 */
export function crearCabecerasComando(
  opciones: OpcionesComandoBeca = {},
): Record<string, string> {
  const cabeceras: Record<string, string> = {
    "Idempotency-Key": opciones.idempotencyKey?.trim() || generarClaveIdempotencia(),
  };

  if (opciones.autorizacionOtpId?.trim()) {
    cabeceras["X-Autorizacion-OTP-Id"] = opciones.autorizacionOtpId.trim();
  }

  return cabeceras;
}

/**
 * Una consulta planificada que el servicio aún no publica responde 404/405/501.
 * La UI usa esta condición para mostrar un estado pendiente en lugar de un error.
 */
export function esErrorContratoPendiente(error: unknown): boolean {
  return (
    error instanceof ApiProblemError &&
    (error.status === 404 || error.status === 405 || error.status === 501)
  );
}

export function esErrorNoEncontrado(error: unknown): boolean {
  return error instanceof ApiProblemError && error.status === 404;
}

/**
 * El proxy BFF devuelve 502 cuando el servicio no está levantado y 503 cuando
 * falta configuración. Un fallo de red llega con estado 0.
 */
export function esErrorServicioNoDisponible(error: unknown): boolean {
  return (
    error instanceof ApiProblemError &&
    (error.status === 0 || error.status === 502 || error.status === 503)
  );
}

export function esErrorConsultaPendiente(error: unknown): boolean {
  return esErrorContratoPendiente(error) || esErrorServicioNoDisponible(error);
}

/**
 * Calcula el hash SHA-256 en hexadecimal que exigen las cargas de PDF de
 * pausas y reportes académicos.
 */
export async function calcularSha256Hex(archivo: File): Promise<string> {
  if (typeof crypto === "undefined" || !crypto.subtle) {
    throw new Error(
      "El navegador no permite calcular la huella del archivo en este contexto. Usa una conexión segura.",
    );
  }

  const contenido = await archivo.arrayBuffer();
  const digest = await crypto.subtle.digest("SHA-256", contenido);

  return Array.from(new Uint8Array(digest))
    .map((byte) => byte.toString(16).padStart(2, "0"))
    .join("")
    .toUpperCase();
}

/**
 * Adjunta un PDF al formulario garantizando que el backend reciba el tipo
 * `application/pdf` que valida junto con la extensión y la firma.
 */
export function agregarPdfAlFormulario(
  formulario: FormData,
  campo: string,
  archivo: File,
): void {
  if (archivo.type.toLowerCase() === "application/pdf") {
    formulario.append(campo, archivo, archivo.name);
    return;
  }

  const archivoPdf = new File([archivo], archivo.name, { type: "application/pdf" });
  formulario.append(campo, archivoPdf, archivo.name);
}

const REEMPLAZOS_LENGUAJE_DOMINIO: ReadonlyArray<readonly [RegExp, string]> = [
  [/\bMS-BEC\b/gi, "Gestión de becas"],
  [/\bMS-POS\b/gi, "Postulaciones"],
  [/\bMS-PRG\b/gi, "Programación académica"],
  [/\bMS-PLT\b/gi, "Plataforma institucional"],
  [/\bMS-AUD\b/gi, "Auditoría"],
  [/\bMS_[A-Z0-9_]+\b/g, "configuración del servicio"],
  [/\bmicroservicio\s+'?becas'?/gi, "servicio de becas"],
  [/\bmicroservicio\b/gi, "servicio"],
];

/** Evita exponer nombres técnicos de servicios en mensajes visibles. */
export function textoVisibleBeca(texto?: string | null): string | undefined {
  if (!texto) return texto ?? undefined;

  return REEMPLAZOS_LENGUAJE_DOMINIO.reduce(
    (resultado, [patron, reemplazo]) => resultado.replace(patron, reemplazo),
    textoVisible(texto),
  );
}

/**
 * Devuelve una copia del error con los textos visibles adaptados al lenguaje
 * de dominio, conservando estado, código y errores de campo.
 */
export function errorVisibleBeca(error: unknown): unknown {
  if (error instanceof ApiProblemError) {
    return new ApiProblemError({
      status: error.status,
      title: textoVisibleBeca(error.title) ?? error.title,
      detail: textoVisibleBeca(error.detail),
      instance: error.instance,
      codigo: error.codigo,
      type: error.type,
      errors: error.errors,
    });
  }

  if (error instanceof Error) {
    return new Error(textoVisibleBeca(error.message) ?? error.message);
  }

  return error;
}

export function esGuid(valor: string): boolean {
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
    valor.trim(),
  );
}

export function validarPdfSeleccionado(archivo: File): string | null {
  if (!archivo.name.toLowerCase().endsWith(".pdf")) {
    return "Selecciona un archivo PDF (.pdf).";
  }
  if (archivo.size <= 0 || archivo.size > 5 * 1024 * 1024) {
    return "El PDF debe pesar más de 0 KB y como máximo 5 MB.";
  }
  if (archivo.type && archivo.type.toLowerCase() !== "application/pdf") {
    return "El archivo seleccionado no tiene un tipo PDF válido.";
  }
  return null;
}

/**
 * Valida extensión, tipo, tamaño y firma `%PDF-` antes de enviar soportes al
 * servicio de becas.
 */
export async function validarPdfBeca(archivo: File): Promise<string | null> {
  const errorBasico = validarPdfSeleccionado(archivo);
  if (errorBasico) {
    return errorBasico;
  }

  try {
    const cabecera = new Uint8Array(await archivo.slice(0, 5).arrayBuffer());
    const firma = String.fromCharCode(...cabecera);
    if (firma !== "%PDF-") {
      return "El archivo seleccionado no contiene un PDF válido.";
    }
  } catch {
    return "No se pudo leer el archivo seleccionado. Intenta nuevamente.";
  }

  return null;
}
