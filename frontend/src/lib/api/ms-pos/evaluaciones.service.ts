import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  EvaluacionDto,
  EvaluacionesCoevaluadoresPostulacionDto,
  EvaluacionesPostulacionDto,
  GuardarBorradorEvaluacionRequest,
  PaginaPosDto,
  ResumenMiEvaluacionDto,
} from "@/lib/api/ms-pos/types";

const BASE = "api/v1/evaluaciones";

export interface ConsultarMisEvaluacionesParams {
  estado?: string;
  pagina?: number;
  tamano?: number;
}

export function obtenerMisEvaluaciones(
  params?: ConsultarMisEvaluacionesParams,
): Promise<PaginaPosDto<ResumenMiEvaluacionDto>> {
  return apiGet<PaginaPosDto<ResumenMiEvaluacionDto>>("postulaciones", `${BASE}/mis-evaluaciones`, {
    query: {
      estado: params?.estado || undefined,
      pagina: params?.pagina,
      tamano: params?.tamano,
    },
  });
}

export function obtenerEvaluacionPorAsignacion(
  asignacionEvaluacionId: string,
): Promise<EvaluacionDto> {
  return apiGet<EvaluacionDto>("postulaciones", `${BASE}/asignaciones/${asignacionEvaluacionId}`);
}

export function guardarBorradorEvaluacion(
  asignacionEvaluacionId: string,
  payload: GuardarBorradorEvaluacionRequest,
): Promise<EvaluacionDto> {
  return apiPut<EvaluacionDto>(
    "postulaciones",
    `${BASE}/asignaciones/${asignacionEvaluacionId}/borrador`,
    payload,
  );
}

export function enviarEvaluacionDefinitiva(
  asignacionEvaluacionId: string,
): Promise<EvaluacionDto> {
  return apiPost<EvaluacionDto>(
    "postulaciones",
    `${BASE}/asignaciones/${asignacionEvaluacionId}/enviar`,
  );
}

export function obtenerCoevaluadoresPostulacion(
  postulacionId: string,
): Promise<EvaluacionesCoevaluadoresPostulacionDto> {
  return apiGet<EvaluacionesCoevaluadoresPostulacionDto>(
    "postulaciones",
    `${BASE}/postulaciones/${postulacionId}/coevaluadores`,
  );
}

export function obtenerEvaluacionesPostulacion(
  postulacionId: string,
): Promise<EvaluacionesPostulacionDto> {
  return apiGet<EvaluacionesPostulacionDto>(
    "postulaciones",
    `${BASE}/postulaciones/${postulacionId}`,
  );
}
