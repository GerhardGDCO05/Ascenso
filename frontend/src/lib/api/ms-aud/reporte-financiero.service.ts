import { apiGet, construirUrlProxy } from "@/lib/api/client";
import { crearErrorRed, parsearProblemDetails } from "@/lib/api/problem-details";
import type { ReporteFinancieroPrograma } from "./types";

const EXCEL = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

function ruta(programaId: string) {
  return `api/v1/reportes/programas/${encodeURIComponent(programaId)}/financiero`;
}

export function obtenerReporteFinanciero(programaId: string, signal: AbortSignal) {
  return apiGet<ReporteFinancieroPrograma>("aud", ruta(programaId), { signal, cache: "no-store" });
}

export async function exportarReporteFinanciero(programaId: string, signal: AbortSignal) {
  // El cliente JSON interpreta las respuestas binarias como texto.
  const url = construirUrlProxy("aud", `${ruta(programaId)}/exportacion`);
  const respuesta = await fetch(url, {
    headers: { Accept: EXCEL },
    cache: "no-store",
    signal: AbortSignal.any([signal, AbortSignal.timeout(30000)]),
  }).catch(() => { throw crearErrorRed("No se pudo descargar el reporte. Inténtalo de nuevo."); });
  if (!respuesta.ok) throw await parsearProblemDetails(respuesta);
  const archivo = await respuesta.blob();
  if (!archivo.size || archivo.type.split(";")[0] !== EXCEL) {
    throw new Error("No se recibió un archivo de Excel válido.");
  }
  return archivo;
}
