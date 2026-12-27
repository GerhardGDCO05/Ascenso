import { apiGet } from "@/lib/api/client";
import type {
  ArchivoExportadoImpacto,
  ExportacionImpactoDto,
  FiltrosReporteImpacto,
  FormatoExportacionImpacto,
  ReporteImpactoDonanteDto,
} from "@/lib/api/ms-aud/types";
import { crearErrorRed, parsearProblemDetails } from "@/lib/api/problem-details";

const BASE = "api/v1/reportes";

function rutaImpacto(donanteId: string): string {
  return `${BASE}/donantes/${encodeURIComponent(donanteId)}/impacto`;
}

/** HU-33A (`RF-33`): reporte de impacto agregado y anonimizado de un donante (`ms-aud`). */
export function obtenerReporteImpactoDonante(
  donanteId: string,
  filtros: FiltrosReporteImpacto = {},
  signal?: AbortSignal,
): Promise<ReporteImpactoDonanteDto> {
  return apiGet<ReporteImpactoDonanteDto>("aud", rutaImpacto(donanteId), {
    query: { periodoId: filtros.periodoId || undefined, programaId: filtros.programaId || undefined },
    signal,
  });
}

function nombreDesdeContentDisposition(valor: string | null): string | null {
  if (!valor) return null;
  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(valor);
  if (utf8?.[1]) return decodeURIComponent(utf8[1]);
  const simple = /filename="?([^";]+)"?/i.exec(valor);
  return simple?.[1] ?? null;
}

/**
 * HU-33B (`RF-33`): descarga el reporte en PDF o Excel con sello institucional, código de
 * verificación y huella SHA-256 (cabeceras `X-Codigo-Verificacion` y `X-Hash-Sha256`).
 */
export async function exportarReporteImpactoDonante(
  donanteId: string,
  formato: FormatoExportacionImpacto,
  filtros: FiltrosReporteImpacto = {},
): Promise<ArchivoExportadoImpacto> {
  const params = new URLSearchParams({ formato });
  if (filtros.periodoId) params.set("periodoId", filtros.periodoId);
  if (filtros.programaId) params.set("programaId", filtros.programaId);
  const url = `/api/proxy/aud/${rutaImpacto(donanteId)}/exportacion?${params.toString()}`;

  let respuesta: Response;
  try {
    respuesta = await fetch(url, { headers: { Accept: "application/pdf, application/octet-stream, */*" } });
  } catch (error) {
    throw crearErrorRed(error instanceof Error ? error.message : undefined);
  }

  if (!respuesta.ok) {
    throw await parsearProblemDetails(respuesta);
  }

  return {
    archivo: await respuesta.blob(),
    nombreArchivo:
      nombreDesdeContentDisposition(respuesta.headers.get("content-disposition")) ??
      `reporte-impacto.${formato}`,
    codigoVerificacion: respuesta.headers.get("x-codigo-verificacion"),
    hashSha256: respuesta.headers.get("x-hash-sha256"),
  };
}

/** HU-33B (`RF-33`): constancia de un reporte exportado para comprobar su autenticidad. */
export function obtenerConstanciaExportacion(codigoVerificacion: string): Promise<ExportacionImpactoDto> {
  return apiGet<ExportacionImpactoDto>("aud", `${BASE}/exportaciones/${encodeURIComponent(codigoVerificacion.trim())}`);
}
