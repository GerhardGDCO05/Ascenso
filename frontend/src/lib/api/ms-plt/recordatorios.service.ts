import { apiGet, apiPut } from "@/lib/api/client";
import type {
  ConfiguracionRecordatorioDto,
  ConfigurarRecordatoriosComiteRequest,
} from "@/lib/api/ms-plt/types";

function construirRutaRecordatoriosComite(programaBecaId: string): string {
  return `api/v1/programas/${encodeURIComponent(programaBecaId)}/configuracion-recordatorios/evaluacion-comite`;
}

export function obtenerConfiguracionRecordatoriosComite(
  programaBecaId: string,
  signal?: AbortSignal,
): Promise<ConfiguracionRecordatorioDto> {
  return apiGet<ConfiguracionRecordatorioDto>(
    "plt",
    construirRutaRecordatoriosComite(programaBecaId),
    signal ? { signal } : undefined,
  );
}

export function configurarRecordatoriosComite(
  programaBecaId: string,
  payload: ConfigurarRecordatoriosComiteRequest,
): Promise<ConfiguracionRecordatorioDto> {
  return apiPut<ConfiguracionRecordatorioDto>(
    "plt",
    construirRutaRecordatoriosComite(programaBecaId),
    payload,
  );
}
