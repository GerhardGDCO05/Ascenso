import { apiGet, apiPost } from "@/lib/api/client";
import {
  aCodigoEnum,
  normalizarEstadoPausa,
  normalizarTipoPausa,
} from "@/lib/api/ms-becas/catalogo";
import {
  agregarPdfAlFormulario,
  calcularSha256Hex,
  crearCabecerasComando,
} from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  ConsultaPausasQuery,
  EvaluarPausaRequest,
  PaginaPausasDto,
  PausaCreadaResponse,
  PausaResumenDto,
  PausaEvaluadaResponse,
  PausaReactivadaResponse,
  ReactivarPausaRequest,
  SolicitarPausaRequest,
} from "@/lib/api/ms-becas/types";

export async function solicitarPausa(
  becaId: string,
  payload: SolicitarPausaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<PausaCreadaResponse> {
  const hash = payload.hashSha256?.trim() || (await calcularSha256Hex(payload.archivo));
  const formulario = new FormData();

  formulario.append("tipoPausa", aCodigoEnum(payload.tipoPausa));
  formulario.append("motivo", payload.motivo);
  formulario.append("fechaInicio", payload.fechaInicio);
  formulario.append("fechaFinEstimada", payload.fechaFinEstimada);
  formulario.append("duracionPeriodosSolicitada", String(payload.duracionPeriodosSolicitada));
  formulario.append("hashSha256", hash);
  agregarPdfAlFormulario(formulario, "archivo", payload.archivo);

  return apiPost<PausaCreadaResponse>(
    "becas",
    `api/v1/becas/${becaId}/pausas`,
    formulario,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function evaluarPausa(
  pausaId: string,
  payload: EvaluarPausaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<PausaEvaluadaResponse> {
  const body = {
    aprobar: payload.aprobar,
    justificacionDictamen: payload.justificacionDictamen,
    fechaRevisionObligatoria: payload.aprobar
      ? payload.fechaRevisionObligatoria?.trim() || null
      : null,
  };

  return apiPost<PausaEvaluadaResponse>(
    "becas",
    `api/v1/pausas/${pausaId}/evaluacion`,
    body,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function reactivarPausa(
  pausaId: string,
  payload: ReactivarPausaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<PausaReactivadaResponse> {
  return apiPost<PausaReactivadaResponse>(
    "becas",
    `api/v1/pausas/${pausaId}/reactivacion`,
    payload,
    { headers: crearCabecerasComando(opciones) },
  );
}

/**
 * Lista de forma paginada y filtrada las solicitudes de pausa y aplazamiento visibles según el rol y alcance.
 */
export async function consultarPausas(
  params: ConsultaPausasQuery = {},
): Promise<PaginaPausasDto> {
  const dto = await apiGet<PaginaPausasDto>("becas", "api/v1/pausas", {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 10,
      busqueda: params.busqueda,
      estado: params.estado,
      tipoPausa: params.tipoPausa,
      programaBecaId: params.programaBecaId,
      becaId: params.becaId,
    },
  });

  return {
    ...dto,
    items: (dto.items ?? []).map((item: PausaResumenDto) => ({
      ...item,
      tipoPausa: normalizarTipoPausa(item.tipoPausa),
      estado: normalizarEstadoPausa(item.estado),
    })),
  };
}
