import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ActivarPeriodoAcademicoRequest,
  ActualizarPeriodoAcademicoRequest,
  CrearPeriodoAcademicoRequest,
  EstadoActivacionCalendarioDto,
  EstadoPeriodoCodigo,
  PeriodoAcademicoDto,
  ResultadoActivacionPeriodoDto,
} from "@/lib/api/ms-plt/types";

export function listarPeriodosAcademicos(
  estado?: EstadoPeriodoCodigo,
): Promise<PeriodoAcademicoDto[]> {
  return apiGet<PeriodoAcademicoDto[]>("plt", "api/v1/periodos-academicos", {
    query: estado ? { estado } : undefined,
  });
}

export function obtenerPeriodoAcademicoActual(): Promise<PeriodoAcademicoDto> {
  return apiGet<PeriodoAcademicoDto>("plt", "api/v1/periodos-academicos/actual");
}

export function obtenerEstadoActivacionCalendario(): Promise<EstadoActivacionCalendarioDto> {
  return apiGet<EstadoActivacionCalendarioDto>(
    "plt",
    "api/v1/periodos-academicos/estado-activacion",
  );
}

export function obtenerPeriodoAcademicoPorId(
  periodoAcademicoId: string,
): Promise<PeriodoAcademicoDto> {
  return apiGet<PeriodoAcademicoDto>(
    "plt",
    `api/v1/periodos-academicos/${encodeURIComponent(periodoAcademicoId)}`,
  );
}

export function crearPeriodoAcademico(
  request: CrearPeriodoAcademicoRequest,
): Promise<PeriodoAcademicoDto> {
  return apiPost<PeriodoAcademicoDto>("plt", "api/v1/periodos-academicos", request);
}

export function actualizarPeriodoAcademico(
  periodoAcademicoId: string,
  request: ActualizarPeriodoAcademicoRequest,
): Promise<PeriodoAcademicoDto> {
  return apiPut<PeriodoAcademicoDto>(
    "plt",
    `api/v1/periodos-academicos/${encodeURIComponent(periodoAcademicoId)}`,
    request,
  );
}

export function activarPeriodoAcademico(
  periodoAcademicoId: string,
  request: ActivarPeriodoAcademicoRequest,
): Promise<ResultadoActivacionPeriodoDto> {
  return apiPost<ResultadoActivacionPeriodoDto>(
    "plt",
    `api/v1/periodos-academicos/${encodeURIComponent(periodoAcademicoId)}/activar`,
    request,
  );
}

export function eliminarPeriodoAcademico(
  periodoAcademicoId: string,
  versionEsperada?: number,
): Promise<void> {
  return apiDelete<void>(
    "plt",
    `api/v1/periodos-academicos/${encodeURIComponent(periodoAcademicoId)}`,
    {
      query: versionEsperada !== undefined ? { versionEsperada } : undefined,
    },
  );
}
