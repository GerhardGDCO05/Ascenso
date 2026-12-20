import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ClonarRubricaRequest,
  CrearRubricaRequest,
  GuardarCriterioRequest,
  RubricaDto,
} from "@/lib/api/ms-pos/types";

const BASE = "api/v1/rubricas";

export function crearRubrica(payload: CrearRubricaRequest): Promise<RubricaDto> {
  return apiPost<RubricaDto>("postulaciones", BASE, payload);
}

export function obtenerRubricaPorId(rubricaId: string): Promise<RubricaDto> {
  return apiGet<RubricaDto>("postulaciones", `${BASE}/${rubricaId}`);
}

export function agregarCriterioRubrica(
  rubricaId: string,
  payload: GuardarCriterioRequest,
): Promise<RubricaDto> {
  return apiPost<RubricaDto>("postulaciones", `${BASE}/${rubricaId}/criterios`, payload);
}

export function editarCriterioRubrica(
  rubricaId: string,
  criterioId: string,
  payload: GuardarCriterioRequest,
): Promise<RubricaDto> {
  return apiPut<RubricaDto>(
    "postulaciones",
    `${BASE}/${rubricaId}/criterios/${criterioId}`,
    payload,
  );
}

export function eliminarCriterioRubrica(
  rubricaId: string,
  criterioId: string,
): Promise<RubricaDto> {
  return apiDelete<RubricaDto>(
    "postulaciones",
    `${BASE}/${rubricaId}/criterios/${criterioId}`,
  );
}

export function publicarRubrica(rubricaId: string): Promise<RubricaDto> {
  return apiPost<RubricaDto>("postulaciones", `${BASE}/${rubricaId}/publicar`);
}

export function clonarRubrica(
  rubricaOrigenId: string,
  payload: ClonarRubricaRequest,
): Promise<RubricaDto> {
  return apiPost<RubricaDto>("postulaciones", `${BASE}/${rubricaOrigenId}/clonar`, payload);
}
