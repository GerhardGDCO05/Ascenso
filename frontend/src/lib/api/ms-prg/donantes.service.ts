import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ActualizarContactoDonanteRequest,
  AporteDonanteDto,
  ConsultarDonantesParams,
  DonanteDetalleDto,
  DonanteResumenDto,
  PaginadoResponse,
  RegistrarAporteDonanteRequest,
  RegistrarDonanteRequest,
} from "@/lib/api/ms-prg/types";

const BASE = "api/v1/donantes";

export function consultarDonantes(
  params: ConsultarDonantesParams = {},
): Promise<PaginadoResponse<DonanteResumenDto>> {
  return apiGet<PaginadoResponse<DonanteResumenDto>>("prg", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      tipoDonante: params.tipoDonante,
      estadoDonante: params.estadoDonante,
      busqueda: params.busqueda,
    },
  });
}

export function obtenerDonantePorId(donanteId: string): Promise<DonanteDetalleDto> {
  return apiGet<DonanteDetalleDto>("prg", `${BASE}/${donanteId}`);
}

export function registrarDonante(
  payload: RegistrarDonanteRequest,
): Promise<DonanteDetalleDto> {
  return apiPost<DonanteDetalleDto>("prg", BASE, payload);
}

export function actualizarContactoDonante(
  donanteId: string,
  payload: ActualizarContactoDonanteRequest,
): Promise<DonanteDetalleDto> {
  return apiPut<DonanteDetalleDto>("prg", `${BASE}/${donanteId}/contacto`, payload);
}

export function desactivarDonante(donanteId: string): Promise<DonanteDetalleDto> {
  return apiPost<DonanteDetalleDto>("prg", `${BASE}/${donanteId}/desactivar`);
}

export function reactivarDonante(donanteId: string): Promise<DonanteDetalleDto> {
  return apiPost<DonanteDetalleDto>("prg", `${BASE}/${donanteId}/reactivar`);
}

export function consultarHistorialAportes(
  donanteId: string,
  periodoAcademicoId?: string,
): Promise<AporteDonanteDto[]> {
  return apiGet<AporteDonanteDto[]>("prg", `${BASE}/${donanteId}/aportes`, {
    query: { periodoAcademicoId },
  });
}

export function registrarAporteDonante(
  donanteId: string,
  payload: RegistrarAporteDonanteRequest,
): Promise<AporteDonanteDto> {
  return apiPost<AporteDonanteDto>("prg", `${BASE}/${donanteId}/aportes`, payload);
}
