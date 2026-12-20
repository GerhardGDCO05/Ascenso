import { apiDelete, apiGet, apiPost } from "@/lib/api/client";
import type {
  AgregarMiembroComiteRequest,
  ComiteEvaluadorDto,
  CrearComiteEvaluadorRequest,
} from "@/lib/api/ms-pos/types";

const BASE = "api/v1/comites-evaluadores";

export function crearComiteEvaluador(
  payload: CrearComiteEvaluadorRequest,
): Promise<ComiteEvaluadorDto> {
  return apiPost<ComiteEvaluadorDto>("postulaciones", BASE, payload);
}

export function obtenerComiteEvaluadorPorId(comiteId: string): Promise<ComiteEvaluadorDto> {
  return apiGet<ComiteEvaluadorDto>("postulaciones", `${BASE}/${comiteId}`);
}

export function obtenerComitePorProgramaYConvocatoria(
  programaBecaId: string,
  convocatoriaId: string,
): Promise<ComiteEvaluadorDto> {
  return apiGet<ComiteEvaluadorDto>(
    "postulaciones",
    `${BASE}/programas/${programaBecaId}/convocatorias/${convocatoriaId}`,
  );
}

export function agregarMiembroComite(
  comiteId: string,
  payload: AgregarMiembroComiteRequest,
): Promise<ComiteEvaluadorDto> {
  return apiPost<ComiteEvaluadorDto>("postulaciones", `${BASE}/${comiteId}/miembros`, payload);
}

export function desvincularMiembroComite(
  comiteId: string,
  miembroId: string,
): Promise<ComiteEvaluadorDto> {
  return apiDelete<ComiteEvaluadorDto>(
    "postulaciones",
    `${BASE}/${comiteId}/miembros/${miembroId}`,
  );
}
