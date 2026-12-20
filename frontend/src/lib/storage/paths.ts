import type { PerfilCargaDocumento } from "@/lib/storage/types";
import { obtenerExtensionDesdeMime } from "@/lib/storage/validation";

function normalizarSegmento(valor: string): string {
  return valor.trim().replace(/^\/+|\/+$/g, "");
}

/**
 * Construye la ruta canónica esperada por `MS-PRG` en Firebase Storage:
 * - RF-13 (aportes): `donantes/{donanteId}/aportes/{uuid}.{ext}`
 * - RF-14 (convenios): `universidades/{universidadId}/convenios/{uuid}.pdf`
 */
export function construirRutaDocumento(
  perfil: PerfilCargaDocumento,
  entidadId: string,
  tipoMime: string,
  uuid: string = crypto.randomUUID(),
): string {
  const idSeguro = normalizarSegmento(entidadId);

  if (perfil === "convenio-universidad") {
    return `universidades/${idSeguro}/convenios/${uuid}.pdf`;
  }

  const extension = obtenerExtensionDesdeMime(tipoMime);
  return `donantes/${idSeguro}/aportes/${uuid}.${extension}`;
}
