import { apiGet } from "@/lib/api/client";
import type { PanelBecasDto } from "@/lib/api/ms-becas/types";

/**
 * Endpoint planificado: resumen operativo del panel de becas (KPIs y
 * actividad reciente). La UI lo consume cuando el backend lo publique y
 * degrada a estado pendiente ante 404/405/501 o servicio no disponible.
 */
export function obtenerPanelBecas(): Promise<PanelBecasDto> {
  return apiGet<PanelBecasDto>("becas", "api/v1/becas/panel");
}
