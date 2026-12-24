import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ConsultarConvocatoriasParams,
  ConvocatoriaDetalleDto,
  ConvocatoriaResumenDto,
  CrearConvocatoriaRequest,
  DocumentoRequeridoDto,
  EditarConvocatoriaRequest,
  GuardarDocumentoRequeridoRequest,
  PaginadoResponse,
  PublicarConvocatoriaRequest,
} from "@/lib/api/ms-prg/types";

const BASE = "api/v1/convocatorias";

export function consultarConvocatorias(
  params: ConsultarConvocatoriasParams = {},
): Promise<PaginadoResponse<ConvocatoriaResumenDto>> {
  return apiGet<PaginadoResponse<ConvocatoriaResumenDto>>("prg", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      estado: params.estado || undefined,
      programaBecaId: params.programaBecaId || undefined,
      busqueda: params.busqueda?.trim() || undefined,
    },
  });
}

export function obtenerConvocatoriaPorId(
  convocatoriaId: string,
): Promise<ConvocatoriaDetalleDto> {
  return apiGet<ConvocatoriaDetalleDto>("prg", `${BASE}/${convocatoriaId}`);
}

export function crearConvocatoria(
  payload: CrearConvocatoriaRequest,
): Promise<ConvocatoriaDetalleDto> {
  return apiPost<ConvocatoriaDetalleDto>("prg", BASE, payload);
}

export function editarConvocatoria(
  convocatoriaId: string,
  payload: EditarConvocatoriaRequest,
): Promise<ConvocatoriaDetalleDto> {
  return apiPut<ConvocatoriaDetalleDto>("prg", `${BASE}/${convocatoriaId}`, payload);
}

export function publicarConvocatoria(
  convocatoriaId: string,
  payload: PublicarConvocatoriaRequest = {},
): Promise<ConvocatoriaDetalleDto> {
  return apiPost<ConvocatoriaDetalleDto>("prg", `${BASE}/${convocatoriaId}/publicar`, payload);
}

export function listarDocumentosRequeridos(
  convocatoriaId: string,
): Promise<DocumentoRequeridoDto[]> {
  return apiGet<DocumentoRequeridoDto[]>(
    "prg",
    `${BASE}/${convocatoriaId}/documentos-requeridos`,
  );
}

export function agregarDocumentoRequerido(
  convocatoriaId: string,
  payload: GuardarDocumentoRequeridoRequest,
): Promise<DocumentoRequeridoDto> {
  return apiPost<DocumentoRequeridoDto>(
    "prg",
    `${BASE}/${convocatoriaId}/documentos-requeridos`,
    payload,
  );
}

export function editarDocumentoRequerido(
  convocatoriaId: string,
  documentoId: string,
  payload: GuardarDocumentoRequeridoRequest,
): Promise<DocumentoRequeridoDto> {
  return apiPut<DocumentoRequeridoDto>(
    "prg",
    `${BASE}/${convocatoriaId}/documentos-requeridos/${documentoId}`,
    payload,
  );
}

export function eliminarDocumentoRequerido(
  convocatoriaId: string,
  documentoId: string,
  versionEsperada?: number,
): Promise<ConvocatoriaDetalleDto> {
  const query =
    typeof versionEsperada === "number"
      ? `?versionEsperada=${encodeURIComponent(String(versionEsperada))}`
      : "";
  return apiDelete<ConvocatoriaDetalleDto>(
    "prg",
    `${BASE}/${convocatoriaId}/documentos-requeridos/${documentoId}${query}`,
  );
}
