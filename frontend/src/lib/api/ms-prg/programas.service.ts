import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  AsignarPresupuestoDonantesRequest,
  ConfigurarCriteriosElegibilidadRequest,
  ConsultarProgramasParams,
  CrearProgramaBecaRequest,
  PaginadoResponse,
  ProgramaBecaDetalleDto,
  ProgramaBecaResumenDto,
  ReajustarPresupuestoDonanteRequest,
} from "@/lib/api/ms-prg/types";

const BASE = "api/v1/programas";

export function consultarProgramas(
  params: ConsultarProgramasParams = {},
): Promise<PaginadoResponse<ProgramaBecaResumenDto>> {
  return apiGet<PaginadoResponse<ProgramaBecaResumenDto>>("prg", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      estado: params.estado,
      periodoInicialId: params.periodoInicialId,
      modalidadCobertura: params.modalidadCobertura,
      busqueda: params.busqueda,
    },
  });
}

export function obtenerProgramaPorId(programaId: string): Promise<ProgramaBecaDetalleDto> {
  return apiGet<ProgramaBecaDetalleDto>("prg", `${BASE}/${programaId}`);
}

export function crearProgramaBeca(
  payload: CrearProgramaBecaRequest,
): Promise<ProgramaBecaDetalleDto> {
  return apiPost<ProgramaBecaDetalleDto>("prg", BASE, payload);
}

export function asignarPresupuestoDonantes(
  programaId: string,
  payload: AsignarPresupuestoDonantesRequest,
): Promise<ProgramaBecaDetalleDto> {
  return apiPost<ProgramaBecaDetalleDto>(
    "prg",
    `${BASE}/${programaId}/asignaciones-presupuesto`,
    payload,
  );
}

export function reajustarPresupuestoDonante(
  programaId: string,
  asignacionId: string,
  payload: ReajustarPresupuestoDonanteRequest,
): Promise<ProgramaBecaDetalleDto> {
  return apiPost<ProgramaBecaDetalleDto>(
    "prg",
    `${BASE}/${programaId}/asignaciones-presupuesto/${asignacionId}/reajustar`,
    payload,
  );
}

export function configurarCriteriosElegibilidad(
  programaId: string,
  payload: ConfigurarCriteriosElegibilidadRequest,
): Promise<ProgramaBecaDetalleDto> {
  return apiPut<ProgramaBecaDetalleDto>(
    "prg",
    `${BASE}/${programaId}/configuracion-elegibilidad`,
    payload,
  );
}
