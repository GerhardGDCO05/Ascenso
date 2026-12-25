import { apiGet, apiPost } from "@/lib/api/client";
import type {
  ClasificacionRanking,
  ConfirmarRankingConvocatoriaRequest,
  DetalleResultadoConsolidadoDto,
  PaginaPosDto,
  RankingConvocatoriaDto,
  ResolverCasoLimiteRankingRequest,
  ResultadoConsolidadoDto,
  RevisarDiscrepanciaConsolidacionRequest,
} from "@/lib/api/ms-pos/types";

const BASE_RESULTADOS = "api/v1/resultados-consolidados";
const BASE_RANKINGS = "api/v1/rankings";

export interface ListarResultadosConsolidadosParams {
  alertaDiscrepancia?: boolean;
  discrepanciaRevisada?: boolean;
  pagina?: number;
  tamano?: number;
}

export interface ObtenerRankingConvocatoriaParams {
  clasificacion?: ClasificacionRanking | string;
  pagina?: number;
  tamano?: number;
}

export function consolidarPostulacion(postulacionId: string): Promise<ResultadoConsolidadoDto> {
  return apiPost<ResultadoConsolidadoDto>(
    "postulaciones",
    `${BASE_RESULTADOS}/postulaciones/${encodeURIComponent(postulacionId)}`,
  );
}

export function revisarDiscrepanciaConsolidacion(
  postulacionId: string,
  payload: RevisarDiscrepanciaConsolidacionRequest,
): Promise<ResultadoConsolidadoDto> {
  return apiPost<ResultadoConsolidadoDto>(
    "postulaciones",
    `${BASE_RESULTADOS}/postulaciones/${encodeURIComponent(postulacionId)}/discrepancia/revisar`,
    payload,
  );
}

export function obtenerDetalleResultadoConsolidado(
  postulacionId: string,
  signal?: AbortSignal,
): Promise<DetalleResultadoConsolidadoDto> {
  return apiGet<DetalleResultadoConsolidadoDto>(
    "postulaciones",
    `${BASE_RESULTADOS}/postulaciones/${encodeURIComponent(postulacionId)}`,
    { signal },
  );
}

export function listarResultadosConsolidadosConvocatoria(
  convocatoriaId: string,
  params?: ListarResultadosConsolidadosParams,
  signal?: AbortSignal,
): Promise<PaginaPosDto<ResultadoConsolidadoDto>> {
  return apiGet<PaginaPosDto<ResultadoConsolidadoDto>>(
    "postulaciones",
    `${BASE_RESULTADOS}/convocatorias/${encodeURIComponent(convocatoriaId)}`,
    {
      query: {
        alertaDiscrepancia: params?.alertaDiscrepancia,
        discrepanciaRevisada: params?.discrepanciaRevisada,
        pagina: params?.pagina,
        tamano: params?.tamano,
      },
      signal,
    },
  );
}

export function obtenerRankingConvocatoria(
  convocatoriaId: string,
  params?: ObtenerRankingConvocatoriaParams,
  signal?: AbortSignal,
): Promise<RankingConvocatoriaDto> {
  return apiGet<RankingConvocatoriaDto>(
    "postulaciones",
    `${BASE_RANKINGS}/convocatorias/${encodeURIComponent(convocatoriaId)}`,
    {
      query: {
        clasificacion: params?.clasificacion || undefined,
        pagina: params?.pagina,
        tamano: params?.tamano,
      },
      signal,
    },
  );
}

export function resolverCasoLimiteRanking(
  convocatoriaId: string,
  payload: ResolverCasoLimiteRankingRequest,
): Promise<RankingConvocatoriaDto> {
  return apiPost<RankingConvocatoriaDto>(
    "postulaciones",
    `${BASE_RANKINGS}/convocatorias/${encodeURIComponent(convocatoriaId)}/casos-limite/resolver`,
    payload,
  );
}

export function confirmarRankingConvocatoria(
  convocatoriaId: string,
  payload: ConfirmarRankingConvocatoriaRequest,
): Promise<RankingConvocatoriaDto> {
  return apiPost<RankingConvocatoriaDto>(
    "postulaciones",
    `${BASE_RANKINGS}/convocatorias/${encodeURIComponent(convocatoriaId)}/confirmar`,
    payload,
  );
}
