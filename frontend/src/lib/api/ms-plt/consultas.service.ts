import { apiGet, apiPost } from "@/lib/api/client";
import type {
  CerrarConsultaEquipoRequest,
  ConsultaBandejaEquipoDto,
  ConsultaDetalleDto,
  ConsultaDetalleEquipoDto,
  ConsultaResumenDto,
  CrearConsultaRequest,
  EnviarMensajeConsultaRequest,
  EstadoConsultaCodigo,
  ListaPaginadaPltDto,
  MensajeConsultaDto,
  ResponderConsultaEquipoRequest,
  ResultadoSincronizacionMensajesDto,
  TipoReferenciaConsultaCodigo,
} from "@/lib/api/ms-plt/types";

const BASE_SOLICITANTE = "api/v1/consultas";
const BASE_EQUIPO = "api/v1/equipo/consultas";

export interface FiltrosMisConsultas {
  estado?: EstadoConsultaCodigo | "";
  tipoReferencia?: TipoReferenciaConsultaCodigo | "";
  pagina?: number;
  tamanoPagina?: number;
}

export interface FiltrosBandejaEquipo {
  estado?: EstadoConsultaCodigo | "";
  tipoReferencia?: TipoReferenciaConsultaCodigo | "";
  programaId?: string | "";
  pagina?: number;
  tamanoPagina?: number;
}

export interface ParametrosSincronizacionMensajes {
  despuesDeFechaUtc?: string;
  despuesDeMensajeId?: string;
  limite?: number;
}

// ----------------------------------------------------------------------------
// Modo Postulante / Becario (RF-32.1)
// ----------------------------------------------------------------------------

export function crearConsulta(payload: CrearConsultaRequest): Promise<ConsultaDetalleDto> {
  return apiPost<ConsultaDetalleDto>("plt", BASE_SOLICITANTE, payload);
}

export function listarMisConsultas(
  filtros: FiltrosMisConsultas = {},
): Promise<ListaPaginadaPltDto<ConsultaResumenDto>> {
  return apiGet<ListaPaginadaPltDto<ConsultaResumenDto>>("plt", `${BASE_SOLICITANTE}/mias`, {
    query: {
      estado: filtros.estado || undefined,
      tipoReferencia: filtros.tipoReferencia || undefined,
      pagina: filtros.pagina ?? 1,
      tamanoPagina: filtros.tamanoPagina ?? 10,
    },
  });
}

export function obtenerMiConsulta(consultaId: string): Promise<ConsultaDetalleDto> {
  return apiGet<ConsultaDetalleDto>("plt", `${BASE_SOLICITANTE}/${consultaId}`);
}

export function sincronizarMensajesConsulta(
  consultaId: string,
  params: ParametrosSincronizacionMensajes = {},
): Promise<ResultadoSincronizacionMensajesDto> {
  return apiGet<ResultadoSincronizacionMensajesDto>(
    "plt",
    `${BASE_SOLICITANTE}/${consultaId}/mensajes`,
    {
      query: {
        despuesDeFechaUtc: params.despuesDeFechaUtc || undefined,
        despuesDeMensajeId: params.despuesDeMensajeId || undefined,
        limite: params.limite ?? undefined,
      },
    },
  );
}

export function enviarMensajeConsulta(
  consultaId: string,
  payload: EnviarMensajeConsultaRequest,
): Promise<MensajeConsultaDto> {
  return apiPost<MensajeConsultaDto>("plt", `${BASE_SOLICITANTE}/${consultaId}/mensajes`, payload);
}

// ----------------------------------------------------------------------------
// Modo Equipo de la Fundación (RF-32.2)
// ----------------------------------------------------------------------------

export function listarBandejaConsultasEquipo(
  filtros: FiltrosBandejaEquipo = {},
): Promise<ListaPaginadaPltDto<ConsultaBandejaEquipoDto>> {
  return apiGet<ListaPaginadaPltDto<ConsultaBandejaEquipoDto>>("plt", BASE_EQUIPO, {
    query: {
      estado: filtros.estado || undefined,
      tipoReferencia: filtros.tipoReferencia || undefined,
      programaId: filtros.programaId || undefined,
      pagina: filtros.pagina ?? 1,
      tamanoPagina: filtros.tamanoPagina ?? 10,
    },
  });
}

export function obtenerConsultaEquipo(consultaId: string): Promise<ConsultaDetalleEquipoDto> {
  return apiGet<ConsultaDetalleEquipoDto>("plt", `${BASE_EQUIPO}/${consultaId}`);
}

export function responderConsultaEquipo(
  consultaId: string,
  payload: ResponderConsultaEquipoRequest,
): Promise<MensajeConsultaDto> {
  return apiPost<MensajeConsultaDto>("plt", `${BASE_EQUIPO}/${consultaId}/respuestas`, payload);
}

export function cerrarConsultaEquipo(
  consultaId: string,
  payload: CerrarConsultaEquipoRequest = {},
): Promise<ConsultaDetalleEquipoDto> {
  return apiPost<ConsultaDetalleEquipoDto>("plt", `${BASE_EQUIPO}/${consultaId}/cerrar`, payload);
}
