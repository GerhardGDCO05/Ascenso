import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  DocumentoPostulacionDto,
  PostulacionDto,
  PostulacionResumenDto,
  RetirarPostulacionRequest,
  VerificacionElegibilidadDto,
} from "@/lib/api/ms-pos/postulante.types";

const BASE = "api/v1/postulaciones";

export function listarMisPostulaciones(): Promise<PostulacionResumenDto[]> {
  return apiGet<PostulacionResumenDto[]>("postulaciones", `${BASE}/mias`);
}

export function obtenerMiPostulacion(postulacionId: string): Promise<PostulacionDto> {
  return apiGet<PostulacionDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(postulacionId)}`,
  );
}

export function obtenerVerificacionElegibilidad(
  postulacionId: string,
): Promise<VerificacionElegibilidadDto> {
  return apiGet<VerificacionElegibilidadDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(postulacionId)}/verificacion-elegibilidad`,
  );
}

export function subsanarDocumentoPostulacion(
  postulacionId: string,
  documentoRequeridoId: string,
  archivo: File,
): Promise<DocumentoPostulacionDto> {
  const formData = new FormData();
  formData.append("Archivo", archivo);

  return apiPut<DocumentoPostulacionDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(postulacionId)}/documentos/${encodeURIComponent(documentoRequeridoId)}/subsanar`,
    formData,
    { timeoutMs: 30_000 },
  );
}

export function retirarPostulacion(
  postulacionId: string,
  request: RetirarPostulacionRequest,
): Promise<PostulacionDto> {
  return apiPost<PostulacionDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(postulacionId)}/retirar`,
    request,
  );
}
