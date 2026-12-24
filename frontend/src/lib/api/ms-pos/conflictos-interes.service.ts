import { apiGet, apiPost } from "@/lib/api/client";
import type {
  AsignarDelegadoConflictoInteresRequest,
  ConflictoInteresDto,
  EstadoSeguimientoConflictoInteres,
  PaginaPosDto,
  RegistrarConflictoInteresRequest,
} from "@/lib/api/ms-pos/types";

export interface ListarConflictosInteresParams {
  convocatoriaId?: string;
  estadoSeguimiento?: EstadoSeguimientoConflictoInteres | string;
  pagina?: number;
  tamano?: number;
}

export function registrarConflictoInteres(
  postulacionId: string,
  payload: RegistrarConflictoInteresRequest,
): Promise<ConflictoInteresDto> {
  return apiPost<ConflictoInteresDto>(
    "postulaciones",
    `api/v1/postulaciones/${encodeURIComponent(postulacionId)}/conflictos-interes`,
    payload,
  );
}

export function obtenerConflictosInteresPostulacion(
  postulacionId: string,
): Promise<ConflictoInteresDto[]> {
  return apiGet<ConflictoInteresDto[]>(
    "postulaciones",
    `api/v1/postulaciones/${encodeURIComponent(postulacionId)}/conflictos-interes`,
  );
}

export function listarConflictosInteres(
  params?: ListarConflictosInteresParams,
): Promise<PaginaPosDto<ConflictoInteresDto>> {
  return apiGet<PaginaPosDto<ConflictoInteresDto>>(
    "postulaciones",
    "api/v1/conflictos-interes",
    {
      query: {
        convocatoriaId: params?.convocatoriaId?.trim() || undefined,
        estadoSeguimiento: params?.estadoSeguimiento?.trim() || undefined,
        pagina: params?.pagina ?? 1,
        tamano: params?.tamano ?? 10,
      },
    },
  );
}

export function asignarDelegadoConflictoInteres(
  postulacionId: string,
  conflictoId: string,
  payload: AsignarDelegadoConflictoInteresRequest,
): Promise<ConflictoInteresDto> {
  return apiPost<ConflictoInteresDto>(
    "postulaciones",
    `api/v1/postulaciones/${encodeURIComponent(postulacionId)}/conflictos-interes/${encodeURIComponent(conflictoId)}/delegacion`,
    payload,
  );
}
