import { apiGet, apiPost } from "@/lib/api/client";
import { normalizarEstadoRenovacion } from "@/lib/api/ms-becas/catalogo";
import { crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  ConsultaRenovacionesQuery,
  EvaluarRenovacionRequest,
  PaginaRenovacionesDto,
  PaginadoResponse,
  SolicitarRenovacionRequest,
  SolicitudRenovacionDto,
} from "@/lib/api/ms-becas/types";

const BASE = "api/v1";

function normalizarSolicitud(dto: SolicitudRenovacionDto): SolicitudRenovacionDto {
  return {
    ...dto,
    estado: normalizarEstadoRenovacion(dto.estado),
  };
}

function normalizarPaginaRenovaciones(
  dto: PaginaRenovacionesDto,
): PaginaRenovacionesDto {
  return {
    ...dto,
    elementos: (dto.elementos ?? []).map(normalizarSolicitud),
  };
}

export async function solicitarRenovacion(
  becaId: string,
  payload: SolicitarRenovacionRequest,
  opciones?: OpcionesComandoBeca,
): Promise<SolicitudRenovacionDto> {
  const dto = await apiPost<SolicitudRenovacionDto>(
    "becas",
    `${BASE}/becas/${becaId}/renovaciones`,
    payload,
    { headers: crearCabecerasComando(opciones) },
  );
  return normalizarSolicitud(dto);
}

export async function evaluarRenovacion(
  solicitudId: string,
  payload: EvaluarRenovacionRequest,
  opciones?: OpcionesComandoBeca,
): Promise<SolicitudRenovacionDto> {
  const dto = await apiPost<SolicitudRenovacionDto>(
    "becas",
    `${BASE}/renovaciones/${solicitudId}/evaluacion`,
    payload,
    { headers: crearCabecerasComando(opciones) },
  );
  return normalizarSolicitud(dto);
}

export async function obtenerRenovacion(
  solicitudId: string,
): Promise<SolicitudRenovacionDto> {
  const dto = await apiGet<SolicitudRenovacionDto>(
    "becas",
    `${BASE}/renovaciones/${solicitudId}`,
  );
  return normalizarSolicitud(dto);
}

export async function listarRenovacionesBeca(
  becaId: string,
  params: { pagina?: number; tamano?: number } = {},
): Promise<PaginaRenovacionesDto> {
  const dto = await apiGet<PaginaRenovacionesDto>(
    "becas",
    `${BASE}/becas/${becaId}/renovaciones`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamano: params.tamano ?? 20,
      },
    },
  );
  return normalizarPaginaRenovaciones(dto);
}

/**
 * Endpoint planificado: listado transversal de renovaciones. El backend
 * actual expone el listado por beca y la consulta por solicitud.
 */
export async function consultarRenovaciones(
  params: ConsultaRenovacionesQuery = {},
): Promise<PaginadoResponse<SolicitudRenovacionDto>> {
  type RespuestaPlaneada = PaginadoResponse<SolicitudRenovacionDto> & {
    elementos?: SolicitudRenovacionDto[];
  };

  const dto = await apiGet<RespuestaPlaneada>("becas", `${BASE}/becas/renovaciones`, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      estado: params.estado,
      becaId: params.becaId,
    },
  });

  const elementos = dto.items ?? dto.elementos ?? [];
  return {
    items: elementos.map(normalizarSolicitud),
    pagina: dto.pagina ?? 1,
    tamanoPagina: dto.tamanoPagina ?? params.tamanoPagina ?? 20,
    totalRegistros: dto.totalRegistros ?? elementos.length,
  };
}
