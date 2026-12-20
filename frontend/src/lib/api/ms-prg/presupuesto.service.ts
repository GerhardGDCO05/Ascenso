import { apiGet, apiPost } from "@/lib/api/client";
import type {
  BalancePresupuestarioProgramaResponse,
  CerrarPeriodoProgramaRequest,
  CierrePeriodoProgramaResponse,
  ConsultarMovimientosParams,
  MovimientoPresupuestarioResponse,
  PaginadoResponse,
} from "@/lib/api/ms-prg/types";

const BASE = "api/v1/programas";

export function obtenerBalancePrograma(
  programaId: string,
): Promise<BalancePresupuestarioProgramaResponse> {
  return apiGet<BalancePresupuestarioProgramaResponse>("prg", `${BASE}/${programaId}/balance`);
}

export function consultarMovimientosPresupuestarios(
  programaId: string,
  params: ConsultarMovimientosParams = {},
): Promise<PaginadoResponse<MovimientoPresupuestarioResponse>> {
  return apiGet<PaginadoResponse<MovimientoPresupuestarioResponse>>(
    "prg",
    `${BASE}/${programaId}/movimientos`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 20,
        tipoMovimiento: params.tipoMovimiento,
        periodoAcademicoId: params.periodoAcademicoId,
        referenciaExternaId: params.referenciaExternaId,
      },
    },
  );
}

export function cerrarPeriodoPrograma(
  programaId: string,
  payload: CerrarPeriodoProgramaRequest,
): Promise<CierrePeriodoProgramaResponse> {
  return apiPost<CierrePeriodoProgramaResponse>(
    "prg",
    `${BASE}/${programaId}/cerrar-periodo`,
    payload,
  );
}
