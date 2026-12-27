import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  NetoMoneda,
  PaqueteAuditoriaDescargado,
  PaqueteAuditoriaDto,
  PlantillaExportacionDto,
  PlantillaExportacionRequest,
} from "@/lib/api/ms-aud/types";
import { crearErrorRed, parsearProblemDetails } from "@/lib/api/problem-details";

const BASE = "api/v1/auditoria-externa";
const PLANTILLAS = `${BASE}/plantillas`;

/** HU-36A (`RF-36`): plantillas de exportación; con `incluirInactivas` también las retiradas. */
export function listarPlantillasExportacion(incluirInactivas = false): Promise<PlantillaExportacionDto[]> {
  return apiGet<PlantillaExportacionDto[]>("aud", PLANTILLAS, { query: { incluirInactivas } });
}

/** HU-36A (`RF-36`): crea una plantilla con periodos, filtros, contenidos y formato. */
export function crearPlantillaExportacion(payload: PlantillaExportacionRequest): Promise<PlantillaExportacionDto> {
  return apiPost<PlantillaExportacionDto>("aud", PLANTILLAS, payload);
}

/** HU-36A (`RF-36`): reemplaza los parámetros de una plantilla activa. */
export function actualizarPlantillaExportacion(
  plantillaId: string,
  payload: PlantillaExportacionRequest,
): Promise<PlantillaExportacionDto> {
  return apiPut<PlantillaExportacionDto>("aud", `${PLANTILLAS}/${encodeURIComponent(plantillaId)}`, payload);
}

/** HU-36A (`RF-36`): retira la plantilla; se conserva para la trazabilidad de sus paquetes. */
export function desactivarPlantillaExportacion(plantillaId: string): Promise<void> {
  return apiPost<void>("aud", `${PLANTILLAS}/${encodeURIComponent(plantillaId)}/desactivacion`);
}

/** Convierte la cabecera `X-Neto-Desembolsado` (`USD=10.00;VES=5.00`) en una lista. */
export function parsearNetoPorMoneda(valor: string | null | undefined): NetoMoneda[] {
  if (!valor) return [];
  return valor
    .split(";")
    .map((par) => par.split("="))
    .filter((partes): partes is [string, string] => partes.length === 2 && Boolean(partes[0]))
    .map(([moneda, neto]) => ({ moneda: moneda.trim(), neto: Number(neto) }))
    .filter((n) => Number.isFinite(n.neto));
}

function nombreDesdeContentDisposition(valor: string | null): string | null {
  if (!valor) return null;
  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(valor);
  if (utf8?.[1]) return decodeURIComponent(utf8[1]);
  return /filename="?([^";]+)"?/i.exec(valor)?.[1] ?? null;
}

/**
 * HU-36B (`RF-36`): genera y descarga el ZIP del paquete. Requiere segundo factor; las
 * cabeceras traen el código de verificación, la huella SHA-256 y el neto por moneda.
 */
export async function generarPaqueteAuditoria(plantillaId: string): Promise<PaqueteAuditoriaDescargado> {
  const url = `/api/proxy/aud/${PLANTILLAS}/${encodeURIComponent(plantillaId)}/paquetes`;
  let respuesta: Response;
  try {
    respuesta = await fetch(url, { method: "POST", headers: { Accept: "application/zip, application/problem+json" } });
  } catch (error) {
    throw crearErrorRed(error instanceof Error ? error.message : undefined);
  }
  if (!respuesta.ok) {
    throw await parsearProblemDetails(respuesta);
  }
  return {
    archivo: await respuesta.blob(),
    nombreArchivo: nombreDesdeContentDisposition(respuesta.headers.get("content-disposition")) ?? "paquete-auditoria.zip",
    codigoVerificacion: respuesta.headers.get("x-codigo-verificacion"),
    hashSha256: respuesta.headers.get("x-hash-sha256"),
    netoPorMoneda: parsearNetoPorMoneda(respuesta.headers.get("x-neto-desembolsado")),
  };
}

/** HU-36B (`RF-36`): constancia de un paquete por su código de verificación. */
export function obtenerConstanciaPaquete(codigoVerificacion: string): Promise<PaqueteAuditoriaDto> {
  return apiGet<PaqueteAuditoriaDto>("aud", `${BASE}/paquetes/${encodeURIComponent(codigoVerificacion.trim())}`);
}
