import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ActualizarPerfilSocioeconomicoRequest,
  PostulanteDto,
  RegistrarPostulanteRequest,
} from "@/lib/api/ms-pos/postulante.types";

const BASE = "api/v1/postulantes";

export function registrarPostulante(
  request: RegistrarPostulanteRequest,
): Promise<PostulanteDto> {
  return apiPost<PostulanteDto>("postulaciones", BASE, request);
}

export function obtenerMiPerfilPostulante(): Promise<PostulanteDto> {
  return apiGet<PostulanteDto>("postulaciones", `${BASE}/mio`);
}

export function actualizarPerfilSocioeconomico(
  request: ActualizarPerfilSocioeconomicoRequest,
): Promise<PostulanteDto> {
  return apiPut<PostulanteDto>("postulaciones", `${BASE}/mio/socioeconomico`, request);
}
