import { apiGet, apiPost } from "@/lib/api/client";
import type {
  ActualizarCostoMatriculaRequest,
  AgregarCarreraElegibleRequest,
  CarreraElegibleDto,
  ConsultarUniversidadesParams,
  ConvenioDto,
  CostoMatriculaReferenciaDto,
  PaginadoResponse,
  RegistrarNuevoConvenioRequest,
  RegistrarUniversidadConvenioRequest,
  UniversidadDetalleDto,
  UniversidadResumenDto,
} from "@/lib/api/ms-prg/types";

const BASE = "api/v1/universidades";

export function consultarUniversidades(
  params: ConsultarUniversidadesParams = {},
): Promise<PaginadoResponse<UniversidadResumenDto>> {
  return apiGet<PaginadoResponse<UniversidadResumenDto>>("prg", BASE, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      estado: params.estado,
      busqueda: params.busqueda,
    },
  });
}

export function obtenerUniversidadPorId(universidadId: string): Promise<UniversidadDetalleDto> {
  return apiGet<UniversidadDetalleDto>("prg", `${BASE}/${universidadId}`);
}

export function registrarUniversidadConvenio(
  payload: RegistrarUniversidadConvenioRequest,
): Promise<UniversidadDetalleDto> {
  return apiPost<UniversidadDetalleDto>("prg", BASE, payload);
}

export function registrarNuevoConvenio(
  universidadId: string,
  payload: RegistrarNuevoConvenioRequest,
): Promise<ConvenioDto> {
  return apiPost<ConvenioDto>("prg", `${BASE}/${universidadId}/convenios`, payload);
}

export function marcarConvenioVencido(
  universidadId: string,
  convenioId: string,
): Promise<ConvenioDto> {
  return apiPost<ConvenioDto>(
    "prg",
    `${BASE}/${universidadId}/convenios/${convenioId}/vencer`,
    {},
  );
}

export function agregarCarreraElegible(
  universidadId: string,
  payload: AgregarCarreraElegibleRequest,
): Promise<CarreraElegibleDto> {
  return apiPost<CarreraElegibleDto>("prg", `${BASE}/${universidadId}/carreras`, payload);
}

export function consultarHistorialCostosCarrera(
  universidadId: string,
  carreraId: string,
  periodoAcademicoId?: string,
): Promise<CostoMatriculaReferenciaDto[]> {
  return apiGet<CostoMatriculaReferenciaDto[]>(
    "prg",
    `${BASE}/${universidadId}/carreras/${carreraId}/costos-matricula`,
    { query: { periodoAcademicoId } },
  );
}

export function actualizarCostoMatricula(
  universidadId: string,
  carreraId: string,
  payload: ActualizarCostoMatriculaRequest,
): Promise<CostoMatriculaReferenciaDto> {
  return apiPost<CostoMatriculaReferenciaDto>(
    "prg",
    `${BASE}/${universidadId}/carreras/${carreraId}/costos-matricula`,
    payload,
  );
}
