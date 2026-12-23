import { apiGet, apiPost } from "@/lib/api/client";
import { aCodigoEnum } from "@/lib/api/ms-becas/catalogo";
import { crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  ConsultaReportesBecasQuery,
  GenerarReporteBecaRequest,
  PaginaReportesBecasDto,
  ReporteGeneradoDto,
} from "@/lib/api/ms-becas/types";

/**
 * Endpoints planificados para el catálogo operativo de reportes de becas.
 * La vista los llama para quedar preparada; ante ausencia de contrato
 * muestra estado pendiente sin simular reportes.
 */
export async function consultarCatalogoReportesBecas(
  params: ConsultaReportesBecasQuery = {},
): Promise<PaginaReportesBecasDto> {
  const dto = await apiGet<PaginaReportesBecasDto>("becas", "api/v1/becas/reportes", {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      tipo: params.tipo,
      periodoAcademicoId: params.periodoAcademicoId,
    },
  });

  return {
    ...dto,
    items: (dto.items ?? []).map((item) => ({
      ...item,
      tipo: typeof item.tipo === "string" ? aCodigoEnum(item.tipo) : item.tipo,
      estado: item.estado ? aCodigoEnum(item.estado) : item.estado,
    })),
  };
}

export function generarReporteBeca(
  payload: GenerarReporteBecaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<ReporteGeneradoDto> {
  return apiPost<ReporteGeneradoDto>("becas", "api/v1/becas/reportes", payload, {
    headers: crearCabecerasComando(opciones),
  });
}
