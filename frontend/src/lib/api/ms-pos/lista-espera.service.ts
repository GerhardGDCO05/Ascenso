import { apiGet, apiPost } from "@/lib/api/client";
import type {
  EntradaListaEsperaDto,
  EstadoListaEspera,
  ListaEsperaConvocatoriaDto,
  PromocionListaEsperaDto,
  PromoverCandidatoListaEsperaRequest,
  RegistrarVacanteLiberadaRequest,
} from "@/lib/api/ms-pos/types";

const BASE = "api/v1/lista-espera";

export interface ObtenerListaEsperaParams {
  estado?: EstadoListaEspera | string;
  pagina?: number;
  tamano?: number;
}

export function obtenerListaEsperaConvocatoria(
  convocatoriaId: string,
  params?: ObtenerListaEsperaParams,
  signal?: AbortSignal,
): Promise<ListaEsperaConvocatoriaDto> {
  return apiGet<ListaEsperaConvocatoriaDto>(
    "postulaciones",
    `${BASE}/convocatorias/${encodeURIComponent(convocatoriaId)}`,
    {
      query: {
        estado: params?.estado || undefined,
        pagina: params?.pagina,
        tamano: params?.tamano,
      },
      signal,
    },
  );
}

export function obtenerSiguienteCandidatoListaEspera(
  convocatoriaId: string,
  signal?: AbortSignal,
): Promise<EntradaListaEsperaDto> {
  return apiGet<EntradaListaEsperaDto>(
    "postulaciones",
    `${BASE}/convocatorias/${encodeURIComponent(convocatoriaId)}/siguiente`,
    { signal },
  );
}

export function registrarVacanteLiberada(
  convocatoriaId: string,
  payload?: RegistrarVacanteLiberadaRequest,
): Promise<EntradaListaEsperaDto> {
  return apiPost<EntradaListaEsperaDto>(
    "postulaciones",
    `${BASE}/convocatorias/${encodeURIComponent(convocatoriaId)}/vacantes-liberadas`,
    payload ?? {},
  );
}

export function promoverEntradaListaEspera(
  convocatoriaId: string,
  entradaListaEsperaId: string,
  payload?: PromoverCandidatoListaEsperaRequest,
): Promise<PromocionListaEsperaDto> {
  return apiPost<PromocionListaEsperaDto>(
    "postulaciones",
    `${BASE}/convocatorias/${encodeURIComponent(convocatoriaId)}/entradas/${encodeURIComponent(entradaListaEsperaId)}/promover`,
    payload ?? {},
  );
}

export function promoverSiguienteCandidatoListaEspera(
  convocatoriaId: string,
  payload?: PromoverCandidatoListaEsperaRequest,
): Promise<PromocionListaEsperaDto> {
  return apiPost<PromocionListaEsperaDto>(
    "postulaciones",
    `${BASE}/convocatorias/${encodeURIComponent(convocatoriaId)}/promover-siguiente`,
    payload ?? {},
  );
}
