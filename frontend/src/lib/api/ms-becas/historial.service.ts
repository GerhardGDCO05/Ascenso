import { apiGet } from "@/lib/api/client";
import type {
  ConsultaBecariosHistorialQuery,
  ConsultaFichaHistorialQuery,
  ConsultaMiHistorialQuery,
  EstadoBecaAuditoriaDto,
  FichaHistorialAuditoriaDto,
  HechoHistorialAuditoriaDto,
  PaginaResultadoAuditoriaDto,
} from "@/lib/api/ms-becas/types";

/**
 * HU-28B (`RF-18` / `RF-28`): becas de un programa y/o periodo académico con su
 * último estado conocido desde el servicio de auditoría (`ms-aud`).
 */
export function buscarBecariosHistorial(
  params: ConsultaBecariosHistorialQuery = {},
): Promise<PaginaResultadoAuditoriaDto<EstadoBecaAuditoriaDto>> {
  return apiGet<PaginaResultadoAuditoriaDto<EstadoBecaAuditoriaDto>>(
    "aud",
    "api/v1/historial/becarios",
    {
      query: {
        programaId: params.programaId,
        periodoId: params.periodoId,
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 20,
      },
    },
  );
}

/**
 * HU-28B (`RF-18` / `RF-28`): ficha integral de una persona con todas sus becas,
 * línea de tiempo paginada de hechos y alertas de doble beneficio (`ms-aud`).
 */
export function obtenerFichaHistorialBecario(
  postulanteId: string,
  params: ConsultaFichaHistorialQuery = {},
): Promise<FichaHistorialAuditoriaDto> {
  return apiGet<FichaHistorialAuditoriaDto>(
    "aud",
    `api/v1/historial/becarios/${encodeURIComponent(postulanteId)}`,
    {
      query: {
        periodoId: params.periodoId,
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 50,
      },
    },
  );
}

/**
 * HU-28A (`RF-28`): línea de tiempo cronológica del becario autenticado en sesión (`ms-aud`).
 */
export function obtenerMiHistorialBecario(
  params: ConsultaMiHistorialQuery = {},
): Promise<PaginaResultadoAuditoriaDto<HechoHistorialAuditoriaDto>> {
  return apiGet<PaginaResultadoAuditoriaDto<HechoHistorialAuditoriaDto>>(
    "aud",
    "api/v1/historial/mi-historial",
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 50,
      },
    },
  );
}
