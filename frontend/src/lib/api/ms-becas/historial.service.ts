import { apiGet } from "@/lib/api/client";
import type {
  ConsultaHistorialQuery,
  PaginaHistorialBecasDto,
} from "@/lib/api/ms-becas/types";

/**
 * Endpoint planificado: historial unificado de becas.
 * El backend actual devuelve el historial embebido en `GET /api/v1/becas/{becaId}`.
 */
export function consultarHistorialBecas(
  params: ConsultaHistorialQuery = {},
): Promise<PaginaHistorialBecasDto> {
  return apiGet<PaginaHistorialBecasDto>("becas", "api/v1/becas/historial", {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      becaId: params.becaId,
      tipoEntidad: params.tipoEntidad,
      periodoAcademicoId: params.periodoAcademicoId,
    },
  });
}
