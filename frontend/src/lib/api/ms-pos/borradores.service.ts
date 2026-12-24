import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  BorradorPostulacionDto,
  BorradorPostulacionResumenDto,
  DocumentoSoporteBorradorDto,
  PostulacionDto,
  ResumenPrevioEnvioBorradorDto,
  UrlPrevisualizacionDocumentoDto,
} from "@/lib/api/ms-pos/postulante.types";

const BASE = "api/v1/borradores-postulacion";

export function iniciarORetomarBorrador(
  convocatoriaId: string,
): Promise<BorradorPostulacionDto> {
  return apiPost<BorradorPostulacionDto>("postulaciones", BASE, { convocatoriaId });
}

export function listarMisBorradores(): Promise<BorradorPostulacionResumenDto[]> {
  return apiGet<BorradorPostulacionResumenDto[]>("postulaciones", `${BASE}/mios`);
}

export function obtenerMiBorrador(borradorId: string): Promise<BorradorPostulacionDto> {
  return apiGet<BorradorPostulacionDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}`,
  );
}

export function cargarDocumentoBorrador(
  borradorId: string,
  documentoRequeridoId: string,
  archivo: File,
): Promise<DocumentoSoporteBorradorDto> {
  const formData = new FormData();
  formData.append("Archivo", archivo);

  return apiPut<DocumentoSoporteBorradorDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}/documentos/${encodeURIComponent(documentoRequeridoId)}`,
    formData,
    { timeoutMs: 30_000 },
  );
}

export function eliminarDocumentoBorrador(
  borradorId: string,
  documentoRequeridoId: string,
): Promise<void> {
  return apiDelete<void>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}/documentos/${encodeURIComponent(documentoRequeridoId)}`,
  );
}

export function descartarBorrador(
  borradorId: string,
  versionEsperada?: number,
): Promise<void> {
  const query =
    typeof versionEsperada === "number"
      ? `?versionEsperada=${encodeURIComponent(String(versionEsperada))}`
      : "";
  return apiDelete<void>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}${query}`,
  );
}

export function obtenerPrevisualizacionDocumentoBorrador(
  borradorId: string,
  documentoRequeridoId: string,
): Promise<UrlPrevisualizacionDocumentoDto> {
  return apiGet<UrlPrevisualizacionDocumentoDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}/documentos/${encodeURIComponent(documentoRequeridoId)}/previsualizacion`,
  );
}

export function obtenerResumenPrevioEnvio(
  borradorId: string,
): Promise<ResumenPrevioEnvioBorradorDto> {
  return apiGet<ResumenPrevioEnvioBorradorDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}/resumen-envio`,
  );
}

export function enviarPostulacion(borradorId: string): Promise<PostulacionDto> {
  return apiPost<PostulacionDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(borradorId)}/enviar`,
    {},
  );
}
