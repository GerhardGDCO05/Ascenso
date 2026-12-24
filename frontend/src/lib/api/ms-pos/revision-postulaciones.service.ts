import { apiGet, apiPost } from "@/lib/api/client";
import type {
  DocumentoPostulacionDto,
  PostulacionDto,
  VerificacionElegibilidadDto,
} from "@/lib/api/ms-pos/postulante.types";
import type {
  AnularElegibilidadPayload,
  FiltrosListadoPostulaciones,
  ListaPaginadaPostulacionesDto,
  ReabrirSubsanacionPayload,
  RechazarDocumentoPayload,
} from "@/lib/api/ms-pos/revision-postulaciones.types";

const BASE = "api/v1/postulaciones";

export function listarPostulacionesEquipo(
  filtros: FiltrosListadoPostulaciones = {},
  signal?: AbortSignal,
): Promise<ListaPaginadaPostulacionesDto> {
  return apiGet<ListaPaginadaPostulacionesDto>("postulaciones", BASE, {
    query: {
      convocatoriaId: filtros.convocatoriaId || undefined,
      estado: filtros.estado || undefined,
      busqueda: filtros.busqueda?.trim() || undefined,
      pagina: filtros.pagina ?? 1,
      tamanioPagina: filtros.tamanioPagina ?? 10,
    },
    signal,
  });
}

export function obtenerPostulacionEquipo(postulacionId: string): Promise<PostulacionDto> {
  return apiGet<PostulacionDto>("postulaciones", `${BASE}/${postulacionId}`);
}

export function obtenerVerificacionElegibilidadEquipo(
  postulacionId: string,
): Promise<VerificacionElegibilidadDto> {
  return apiGet<VerificacionElegibilidadDto>(
    "postulaciones",
    `${BASE}/${postulacionId}/verificacion-elegibilidad`,
  );
}

export function aprobarDocumentoPostulacion(
  postulacionId: string,
  documentoRequeridoId: string,
): Promise<PostulacionDto> {
  return apiPost<PostulacionDto>(
    "postulaciones",
    `${BASE}/${postulacionId}/documentos/${documentoRequeridoId}/aprobar`,
  );
}

export function rechazarDocumentoPostulacion(
  postulacionId: string,
  documentoRequeridoId: string,
  payload: RechazarDocumentoPayload,
): Promise<DocumentoPostulacionDto> {
  return apiPost<DocumentoPostulacionDto>(
    "postulaciones",
    `${BASE}/${postulacionId}/documentos/${documentoRequeridoId}/rechazar`,
    payload,
  );
}

export function reabrirSubsanacionDocumental(
  postulacionId: string,
  payload: ReabrirSubsanacionPayload,
): Promise<PostulacionDto> {
  return apiPost<PostulacionDto>(
    "postulaciones",
    `${BASE}/${postulacionId}/reabrir-subsanacion`,
    payload,
  );
}

export function anularElegibilidadPostulacion(
  postulacionId: string,
  payload: AnularElegibilidadPayload,
): Promise<PostulacionDto> {
  return apiPost<PostulacionDto>(
    "postulaciones",
    `${BASE}/${postulacionId}/anular-elegibilidad`,
    payload,
  );
}

export function construirUrlArchivoDocumentoPostulacion(
  postulacionId: string,
  documentoRequeridoId: string,
  version?: number,
): string {
  const query = version && version > 0 ? `?version=${version}` : "";
  return `/api/proxy/postulaciones/${BASE}/${postulacionId}/documentos/${documentoRequeridoId}/archivo${query}`;
}
