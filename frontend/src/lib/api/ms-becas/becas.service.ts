import { apiGet, apiPost } from "@/lib/api/client";
import { agregarPdfAlFormulario, crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  BecaDto,
  CompromisoCargadoDto,
  CompromisoRevisadoDto,
  ConsultaBecasQuery,
  PaginaBecasDto,
  ReanudarBecaRequest,
  RevisarCompromisoRequest,
  RevocarBecaRequest,
  SuspenderBecaRequest,
} from "@/lib/api/ms-becas/types";

const BASE = "api/v1/becas";

/** Consulta una beca por identificador (dueño o coordinación con alcance). */
export function obtenerBeca(becaId: string): Promise<BecaDto> {
  return apiGet<BecaDto>("becas", `${BASE}/${becaId}`);
}

/**
 * Endpoint planificado en el backend: listado paginado de becas.
 * La vista lo invoca para quedar lista; ante 404/405/501 muestra estado
 * pendiente de contrato sin fabricar registros.
 */
export function consultarBecas(params: ConsultaBecasQuery = {}): Promise<PaginaBecasDto> {
  return apiGet<PaginaBecasDto>("becas", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      estado: params.estado,
      programaBecaId: params.programaBecaId,
      periodoAcademicoId: params.periodoAcademicoId,
    },
  });
}

export async function suspenderBeca(
  becaId: string,
  payload: SuspenderBecaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<string> {
  const body: SuspenderBecaRequest = {
    motivo: payload.motivo,
    requisitosParaReanudar: payload.requisitosParaReanudar,
    fechaInicio: payload.fechaInicio,
    fechaRevision: payload.fechaRevision ?? null,
    esIndefinida: payload.esIndefinida,
    justificacion: payload.justificacion,
  };

  return apiPost<string>("becas", `${BASE}/${becaId}/suspender`, body, {
    headers: crearCabecerasComando(opciones),
  });
}

export async function reanudarBeca(
  becaId: string,
  payload: ReanudarBecaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<string> {
  return apiPost<string>("becas", `${BASE}/${becaId}/reanudar`, payload, {
    headers: crearCabecerasComando(opciones),
  });
}

export async function revocarBeca(
  becaId: string,
  payload: RevocarBecaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<void> {
  await apiPost<unknown>("becas", `${BASE}/${becaId}/revocar`, payload, {
    headers: crearCabecerasComando(opciones),
  });
}

export function cargarCompromiso(
  becaId: string,
  archivo: File,
  opciones?: OpcionesComandoBeca,
): Promise<CompromisoCargadoDto> {
  const formulario = new FormData();
  agregarPdfAlFormulario(formulario, "archivo", archivo);

  return apiPost<CompromisoCargadoDto>(
    "becas",
    `${BASE}/${becaId}/compromisos`,
    formulario,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function revisarCompromiso(
  compromisoId: string,
  payload: RevisarCompromisoRequest,
  opciones?: OpcionesComandoBeca,
): Promise<CompromisoRevisadoDto> {
  const body: RevisarCompromisoRequest = {
    aprobar: payload.aprobar,
    observaciones: payload.observaciones?.trim() || null,
  };

  return apiPost<CompromisoRevisadoDto>(
    "becas",
    `${BASE}/compromisos/${compromisoId}/revision`,
    body,
    { headers: crearCabecerasComando(opciones) },
  );
}
