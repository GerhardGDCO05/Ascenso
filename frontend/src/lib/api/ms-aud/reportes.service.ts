import { apiGet } from "@/lib/api/client";
import type {
  ConsultarPanelInstitucionalParams,
  PanelInstitucionalDto,
} from "@/lib/api/ms-aud/types";

const RUTA_PANEL_INSTITUCIONAL = "api/v1/reportes/institucional";

export interface ObtenerPanelInstitucionalOptions {
  signal?: AbortSignal;
}

function normalizarParametro(valor?: string | null): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

/**
 * Obtiene los indicadores institucionales consolidados y el balance
 * presupuestario por moneda desde el servicio de reportería (`ms-aud`).
 */
export function obtenerPanelInstitucional(
  filtros: ConsultarPanelInstitucionalParams = {},
  options: ObtenerPanelInstitucionalOptions = {},
): Promise<PanelInstitucionalDto> {
  return apiGet<PanelInstitucionalDto>("aud", RUTA_PANEL_INSTITUCIONAL, {
    query: {
      periodoId: normalizarParametro(filtros.periodoId),
      universidadId: normalizarParametro(filtros.universidadId),
      carreraId: normalizarParametro(filtros.carreraId),
      programaId: normalizarParametro(filtros.programaId),
    },
    signal: options.signal,
  });
}
