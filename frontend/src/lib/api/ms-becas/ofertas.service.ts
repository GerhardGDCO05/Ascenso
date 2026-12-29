import { apiGet, apiPost, construirUrlProxy } from "@/lib/api/client";
import { crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  AnularOfertaRequest,
  ConsultaAdjudicablesQuery,
  ConsultaOfertasQuery,
  EmitirOfertaRequest,
  OfertaBecaDto,
  OfertaEmitidaDto,
  OfertaRespondidaDto,
  PaginaAdjudicablesDto,
  PaginaOfertasDto,
  RechazarOfertaRequest,
} from "@/lib/api/ms-becas/types";

const BASE = "api/v1/becas/ofertas";

/** Las cartas locales requieren sesión. Las URL firmadas de Firebase se usan intactas. */
export function enlaceCartaOferta(url: string): string {
  return url.startsWith("/" + BASE + "/") ? construirUrlProxy("becas", url) : url;
}

export function emitirOferta(
  payload: EmitirOfertaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<OfertaEmitidaDto> {
  return apiPost<OfertaEmitidaDto>("becas", BASE, payload, {
    headers: crearCabecerasComando(opciones),
  });
}

export function obtenerOferta(ofertaId: string): Promise<OfertaBecaDto> {
  return apiGet<OfertaBecaDto>("becas", `${BASE}/${ofertaId}`);
}

export function aceptarOferta(
  ofertaId: string,
  opciones?: OpcionesComandoBeca,
): Promise<OfertaRespondidaDto> {
  return apiPost<OfertaRespondidaDto>("becas", `${BASE}/${ofertaId}/aceptar`, undefined, {
    headers: crearCabecerasComando(opciones),
  });
}

export async function rechazarOferta(
  ofertaId: string,
  payload: RechazarOfertaRequest = {},
  opciones?: OpcionesComandoBeca,
): Promise<void> {
  const body: RechazarOfertaRequest = {
    motivo: payload.motivo?.trim() || null,
  };

  await apiPost<unknown>("becas", `${BASE}/${ofertaId}/rechazar`, body, {
    headers: crearCabecerasComando(opciones),
  });
}

export async function anularOferta(
  ofertaId: string,
  payload: AnularOfertaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<void> {
  await apiPost<unknown>("becas", `${BASE}/${ofertaId}/anular`, payload, {
    headers: crearCabecerasComando(opciones),
  });
}

/**
 * Listado paginado y filtrado de ofertas según el rol y alcance del usuario.
 */
export function consultarOfertas(params: ConsultaOfertasQuery = {}): Promise<PaginaOfertasDto> {
  return apiGet<PaginaOfertasDto>("becas", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 10,
      busqueda: params.busqueda,
      programaBecaId: params.programaBecaId,
      periodoAcademicoId: params.periodoAcademicoId,
      estado: params.estado,
    },
  });
}

/**
 * Endpoint planificado para la bandeja de otorgamiento. Mientras no exista,
 * la vista permite emitir ofertas ingresando el identificador de postulación.
 */
export function consultarPostulacionesAdjudicables(
  params: ConsultaAdjudicablesQuery = {},
): Promise<PaginaAdjudicablesDto> {
  return apiGet<PaginaAdjudicablesDto>("becas", "api/v1/becas/postulaciones-adjudicables", {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      programaBecaId: params.programaBecaId,
      periodoAcademicoId: params.periodoAcademicoId,
      resultado: params.resultado,
    },
  });
}
