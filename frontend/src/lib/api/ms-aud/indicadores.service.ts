import { apiGet } from "@/lib/api/client";
import type {
  ConsultarIndicadoresDireccionParams,
  PanelIndicadoresDireccionDto,
} from "@/lib/api/ms-aud/types";

const RUTA_INDICADORES_DIRECCION = "api/v1/indicadores/direccion";

export interface ObtenerIndicadoresDireccionOptions {
  signal?: AbortSignal;
}

function normalizarParametroTexto(valor?: string | null): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function normalizarMoneda(moneda?: string | null): string | undefined {
  const limpia = moneda?.trim().toUpperCase();
  return limpia ? limpia : undefined;
}

/**
 * Obtiene el resumen global y el desglose por programa y periodo del panel de
 * indicadores de Dirección a través del proxy BFF de auditoría.
 */
export function obtenerIndicadoresDireccion(
  filtros: ConsultarIndicadoresDireccionParams = {},
  options: ObtenerIndicadoresDireccionOptions = {},
): Promise<PanelIndicadoresDireccionDto> {
  const periodoAcademicoId = normalizarParametroTexto(filtros.periodoAcademicoId);
  const programaBecaId = normalizarParametroTexto(filtros.programaBecaId);
  const moneda = normalizarMoneda(filtros.moneda);

  return apiGet<PanelIndicadoresDireccionDto>("aud", RUTA_INDICADORES_DIRECCION, {
    query: {
      periodoAcademicoId,
      programaBecaId,
      moneda,
    },
    signal: options.signal,
  });
}
