import { apiGet, apiPut } from "@/lib/api/client";
import type {
  ConfiguracionRecordatorioDto,
  ConfigurarRecordatoriosComiteRequest,
} from "@/lib/api/ms-plt/types";

/**
 * Segmento de ruta de cada tipo de plazo con recordatorios configurables: comité evaluador (RF-31)
 * y plazos del postulante y becario (RF-30).
 */
export type TipoPlazoRecordatorioRuta =
  | "evaluacion-comite"
  | "subsanacion-documental"
  | "aceptacion-oferta"
  | "entrega-reporte-academico"
  | "solicitud-renovacion"
  | "revision-suspension";

function construirRutaRecordatorios(
  programaBecaId: string,
  tipoPlazo: TipoPlazoRecordatorioRuta,
): string {
  return `api/v1/programas/${encodeURIComponent(programaBecaId)}/configuracion-recordatorios/${tipoPlazo}`;
}

export function obtenerConfiguracionRecordatorios(
  programaBecaId: string,
  tipoPlazo: TipoPlazoRecordatorioRuta,
  signal?: AbortSignal,
): Promise<ConfiguracionRecordatorioDto> {
  return apiGet<ConfiguracionRecordatorioDto>(
    "plt",
    construirRutaRecordatorios(programaBecaId, tipoPlazo),
    signal ? { signal } : undefined,
  );
}

export function configurarRecordatorios(
  programaBecaId: string,
  tipoPlazo: TipoPlazoRecordatorioRuta,
  payload: ConfigurarRecordatoriosComiteRequest,
): Promise<ConfiguracionRecordatorioDto> {
  return apiPut<ConfiguracionRecordatorioDto>(
    "plt",
    construirRutaRecordatorios(programaBecaId, tipoPlazo),
    payload,
  );
}

export function obtenerConfiguracionRecordatoriosComite(
  programaBecaId: string,
  signal?: AbortSignal,
): Promise<ConfiguracionRecordatorioDto> {
  return obtenerConfiguracionRecordatorios(
    programaBecaId,
    "evaluacion-comite",
    signal,
  );
}

export function configurarRecordatoriosComite(
  programaBecaId: string,
  payload: ConfigurarRecordatoriosComiteRequest,
): Promise<ConfiguracionRecordatorioDto> {
  return configurarRecordatorios(programaBecaId, "evaluacion-comite", payload);
}
