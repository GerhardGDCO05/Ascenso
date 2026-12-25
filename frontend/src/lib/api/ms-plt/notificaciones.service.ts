import { apiGet, apiPost } from "@/lib/api/client";
import type { ListaPaginadaPltDto, NotificacionDto } from "@/lib/api/ms-plt/types";

const BASE = "api/v1/notificaciones";

export const TAMANO_PAGINA_NOTIFICACIONES_DEFECTO = 20;
export const TAMANO_PAGINA_NOTIFICACIONES_MAX = 50;

export interface ListarMisNotificacionesParams {
  soloNoLeidas?: boolean;
  pagina?: number;
  tamanoPagina?: number;
  signal?: AbortSignal;
}

function normalizarPagina(pagina?: number): number {
  if (typeof pagina !== "number" || !Number.isFinite(pagina)) {
    return 1;
  }
  return Math.max(1, Math.trunc(pagina));
}

function normalizarTamanoPagina(tamanoPagina?: number): number {
  if (typeof tamanoPagina !== "number" || !Number.isFinite(tamanoPagina)) {
    return TAMANO_PAGINA_NOTIFICACIONES_DEFECTO;
  }
  return Math.min(TAMANO_PAGINA_NOTIFICACIONES_MAX, Math.max(1, Math.trunc(tamanoPagina)));
}

export function listarMisNotificaciones(
  params: ListarMisNotificacionesParams = {},
): Promise<ListaPaginadaPltDto<NotificacionDto>> {
  return apiGet<ListaPaginadaPltDto<NotificacionDto>>("plt", `${BASE}/mias`, {
    query: {
      soloNoLeidas: params.soloNoLeidas ?? false,
      pagina: normalizarPagina(params.pagina),
      tamanoPagina: normalizarTamanoPagina(params.tamanoPagina),
    },
    signal: params.signal,
  });
}

export async function contarMisNotificacionesNoLeidas(signal?: AbortSignal): Promise<number> {
  const resultado = await apiGet<ListaPaginadaPltDto<NotificacionDto>>("plt", `${BASE}/mias`, {
    query: {
      soloNoLeidas: true,
      pagina: 1,
      tamanoPagina: 1,
    },
    signal,
  });

  return resultado.totalRegistros;
}

export function marcarNotificacionLeida(notificacionId: string): Promise<void> {
  return apiPost<void>("plt", `${BASE}/${encodeURIComponent(notificacionId)}/lectura`);
}
