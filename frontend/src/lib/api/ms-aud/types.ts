export interface PresupuestoIndicadorMonedaDto {
  moneda: string;
  presupuestoGestionado: number;
  presupuestoEjecutado: number;
  presupuestoComprometido: number;
  presupuestoDisponible: number;
  porcentajeEjecutado: number;
}

export interface ResumenGlobalIndicadoresDireccionDto {
  postulantesRecibidos: number;
  postulantesActivosCiclo: number;
  becasActivadas: number;
  tasaAprobacionPorcentaje: number;
  becariosEnRiesgoIncumplimiento: number;
  totalesFinancierosPorMoneda: PresupuestoIndicadorMonedaDto[];
  ultimaActualizacionTiempoRealUtc: string | null;
}

export interface IndicadorDireccionItemDto {
  id: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  postulantesRecibidos: number;
  postulantesActivosCiclo: number;
  becasActivadas: number;
  tasaAprobacionPorcentaje: number;
  becariosEnRiesgoIncumplimiento: number;
  presupuestosPorMoneda: PresupuestoIndicadorMonedaDto[];
  ultimaActualizacionTiempoRealUtc: string;
}

export interface FiltrosIndicadoresDireccionDto {
  periodoAcademicoId: string | null;
  programaBecaId: string | null;
  moneda: string | null;
}

export interface PanelIndicadoresDireccionDto {
  resumenGlobal: ResumenGlobalIndicadoresDireccionDto;
  indicadores: IndicadorDireccionItemDto[];
  filtrosAplicados: FiltrosIndicadoresDireccionDto;
}

export interface IndicadorDireccionActualizadoNotificacion {
  programaBecaId: string;
  periodoAcademicoId: string;
  ultimaActualizacionTiempoRealUtc: string;
  tipoEvento: string;
}

export interface ConsultarIndicadoresDireccionParams {
  periodoAcademicoId?: string | null;
  programaBecaId?: string | null;
  moneda?: string | null;
}
