import { apiGet, apiPost } from "@/lib/api/client";
import type {
  AsignacionesPostulacionDto,
  AsignarEvaluadoresPostulacionRequest,
  AutorizarExcepcionEvaluadorUnicoRequest,
  CargaEvaluadorDto,
  ExcepcionEvaluadorUnicoDto,
  MiAsignacionDto,
  PaginaPosDto,
} from "@/lib/api/ms-pos/types";

const BASE = "api/v1/asignaciones-evaluacion";

export function asignarEvaluadoresPostulacion(
  payload: AsignarEvaluadoresPostulacionRequest,
): Promise<AsignacionesPostulacionDto> {
  const cuerpo =
    "usuariosEvaluadoresIds" in payload && payload.usuariosEvaluadoresIds !== undefined
      ? {
          comiteId: payload.comiteId,
          postulacionId: payload.postulacionId,
          fechaLimiteEvaluacion: payload.fechaLimiteEvaluacion,
          usuariosEvaluadoresIds: payload.usuariosEvaluadoresIds,
        }
      : {
          comiteId: payload.comiteId,
          postulacionId: payload.postulacionId,
          fechaLimiteEvaluacion: payload.fechaLimiteEvaluacion,
          cantidadEvaluadores: payload.cantidadEvaluadores,
        };

  return apiPost<AsignacionesPostulacionDto>("postulaciones", BASE, cuerpo);
}

export function obtenerAsignacionesPorPostulacion(
  postulacionId: string,
): Promise<AsignacionesPostulacionDto> {
  return apiGet<AsignacionesPostulacionDto>(
    "postulaciones",
    `${BASE}/postulaciones/${postulacionId}`,
  );
}

export function obtenerCargaEvaluadoresComite(comiteId: string): Promise<CargaEvaluadorDto[]> {
  return apiGet<CargaEvaluadorDto[]>("postulaciones", `${BASE}/comites/${comiteId}/carga`);
}

export function autorizarExcepcionEvaluadorUnico(
  postulacionId: string,
  payload: AutorizarExcepcionEvaluadorUnicoRequest,
): Promise<ExcepcionEvaluadorUnicoDto> {
  return apiPost<ExcepcionEvaluadorUnicoDto>(
    "postulaciones",
    `${BASE}/postulaciones/${postulacionId}/excepcion-evaluador-unico`,
    payload,
  );
}

export function obtenerExcepcionEvaluadorUnico(
  postulacionId: string,
): Promise<ExcepcionEvaluadorUnicoDto> {
  return apiGet<ExcepcionEvaluadorUnicoDto>(
    "postulaciones",
    `${BASE}/postulaciones/${postulacionId}/excepcion-evaluador-unico`,
  );
}

export interface ConsultarMisAsignacionesParams {
  estado?: string;
  pagina?: number;
  tamano?: number;
}

export function obtenerMisAsignaciones(
  params?: ConsultarMisAsignacionesParams,
): Promise<PaginaPosDto<MiAsignacionDto>> {
  return apiGet<PaginaPosDto<MiAsignacionDto>>("postulaciones", `${BASE}/mis-asignaciones`, {
    query: {
      estado: params?.estado || undefined,
      pagina: params?.pagina,
      tamano: params?.tamano,
    },
  });
}
