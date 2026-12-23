import { apiGet } from "@/lib/api/client";
import { aCodigoEnum } from "@/lib/api/ms-becas/catalogo";
import type {
  ConsultaConfiguracionQuery,
  PaginaConfiguracionBecasDto,
} from "@/lib/api/ms-becas/types";

/**
 * Endpoint planificado: configuración y parámetros de becas.
 * La vista lo consume para quedar lista; si el backend responde 404/405/501
 * o el servicio no está disponible, muestra un estado pendiente explícito.
 */
export async function consultarConfiguracionBecas(
  params: ConsultaConfiguracionQuery = {},
): Promise<PaginaConfiguracionBecasDto> {
  const dto = await apiGet<PaginaConfiguracionBecasDto>("becas", "api/v1/becas/configuracion", {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      tipo: params.tipo,
      origen: params.origen,
    },
  });

  return {
    ...dto,
    items: (dto.items ?? []).map((item) => ({
      ...item,
      tipo: typeof item.tipo === "string" ? aCodigoEnum(item.tipo) : item.tipo,
    })),
  };
}
