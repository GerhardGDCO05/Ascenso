import { apiGet } from "@/lib/api/client";
import type {
  ConsultarRegistrosAuditoriaParams,
  PaginaAuditoriaDto,
  RegistroAuditoriaDto,
  ResultadoIntegridadCadenaDto,
} from "@/lib/api/ms-aud/types";

const RUTA_REGISTROS = "api/v1/auditoria/registros";
const RUTA_INTEGRIDAD = "api/v1/auditoria/integridad";

function limpiar(valor?: string | null): string | undefined {
  const texto = valor?.trim();
  return texto ? texto : undefined;
}

/**
 * HU-35B (`RF-35`): busca en la bitácora inmutable por rango de fechas, becario, beca,
 * programa o usuario resolutor, en orden cronológico y paginada (`ms-aud`).
 */
export function buscarRegistrosAuditoria(
  filtros: ConsultarRegistrosAuditoriaParams = {},
  signal?: AbortSignal,
): Promise<PaginaAuditoriaDto<RegistroAuditoriaDto>> {
  return apiGet<PaginaAuditoriaDto<RegistroAuditoriaDto>>("aud", RUTA_REGISTROS, {
    query: {
      desde: limpiar(filtros.desde),
      hasta: limpiar(filtros.hasta),
      postulanteId: limpiar(filtros.postulanteId),
      becaId: limpiar(filtros.becaId),
      programaId: limpiar(filtros.programaId),
      usuarioAutorId: limpiar(filtros.usuarioAutorId),
      pagina: filtros.pagina ?? 1,
      tamanoPagina: filtros.tamanoPagina ?? 20,
    },
    signal,
  });
}

/**
 * HU-35B (`RF-35`): recalcula la cadena SHA-256 de la bitácora e informa si está íntegra
 * o la primera secuencia alterada (`ms-aud`).
 */
export function verificarIntegridadBitacora(signal?: AbortSignal): Promise<ResultadoIntegridadCadenaDto> {
  return apiGet<ResultadoIntegridadCadenaDto>("aud", RUTA_INTEGRIDAD, { signal });
}
