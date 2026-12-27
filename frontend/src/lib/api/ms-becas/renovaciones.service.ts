import { apiGet, apiPost } from "@/lib/api/client";
import { normalizarEstadoRenovacion } from "@/lib/api/ms-becas/catalogo";
import { crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  ConsultaRenovacionesQuery,
  EvaluarRenovacionRequest,
  PaginaRenovacionesDto,
  PaginadoResponse,
  RenovacionResumenDto,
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
 * Lista de forma paginada y filtrada las solicitudes de renovación visibles según el rol y alcance.
 */
export async function consultarRenovaciones(
  params: ConsultaRenovacionesQuery = {},
): Promise<PaginadoResponse<RenovacionResumenDto>> {
  const dto = await apiGet<PaginadoResponse<RenovacionResumenDto>>(
    "becas",
    `${BASE}/becas/renovaciones`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 10,
        busqueda: params.busqueda,
        estado: params.estado,
        programaBecaId: params.programaBecaId,
        periodoAcademicoId: params.periodoAcademicoId,
        becaId: params.becaId,
      },
    },
  );

  const elementos = dto.items ?? [];
  return {
    items: elementos.map((item) => ({
      ...item,
      estado: normalizarEstadoRenovacion(item.estado),
    })),
    pagina: dto.pagina ?? 1,
    tamanoPagina: dto.tamanoPagina ?? params.tamanoPagina ?? 10,
    totalRegistros: dto.totalRegistros ?? elementos.length,
  };
}
