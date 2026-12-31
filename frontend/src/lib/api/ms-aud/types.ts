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

// --------------------------- Panel Institucional (HU-34A) ---------------------------

export interface BalancePresupuestarioInstitucionalDto {
  moneda: string;
  presupuestoAsignado: number;
  montoDesembolsado: number;
  saldoPorEjecutar: number;
  porcentajeEjecutado: number;
}

export interface MetricaProgramaInstitucionalDto {
  programaBecaId: string;
  postulantes: number;
  becariosActivos: number;
}

export interface PanelInstitucionalDto {
  totalPostulantes: number;
  becariosActivos: number;
  balances: BalancePresupuestarioInstitucionalDto[];
  porPrograma: MetricaProgramaInstitucionalDto[];
  fechaCorte: string;
}

export interface ConsultarPanelInstitucionalParams {
  periodoId?: string | null;
  universidadId?: string | null;
  carreraId?: string | null;
  programaId?: string | null;
}

/** Página genérica que devuelve `ms-aud` (`PaginaResultado<T>`). */
export interface PaginaAuditoriaDto<T> {
  elementos: T[];
  pagina: number;
  tamanoPagina: number;
  totalElementos: number;
  totalPaginas: number;
}

/** Fila de la bitácora inmutable de decisiones (`HU-35B`). */
export interface RegistroAuditoriaDto {
  secuencia: number;
  fechaHoraExacta: string;
  microservicioOrigen: string;
  usuarioAutorId: string;
  rolAutor: string;
  nombreAutor: string;
  tipoAccion: string;
  entidadAfectada: string;
  idEntidadAfectada: string;
  estadoAnterior: string | null;
  estadoNuevo: string;
  motivoJustificado: string;
  postulanteEstudianteId: string | null;
  becaId: string | null;
  programaBecaId: string | null;
  operacionCriticaConOtp: boolean;
  hashRegistro: string;
}

/** Resultado de recalcular la cadena SHA-256 de la bitácora (`HU-35B`). */
export interface ResultadoIntegridadCadenaDto {
  esIntegra: boolean;
  registrosVerificados: number;
  secuenciaComprometida: number | null;
  fechaVerificacion: string;
}

export interface ConsultarRegistrosAuditoriaParams {
  desde?: string | null;
  hasta?: string | null;
  postulanteId?: string | null;
  becaId?: string | null;
  programaId?: string | null;
  usuarioAutorId?: string | null;
  pagina?: number;
  tamanoPagina?: number;
}

// ============================================================================
// RF-33 — Reporte de impacto a donantes y consentimientos del becario
// ============================================================================

/** Cantidad de becarios de una categoría; las pequeñas se agrupan en `OTROS`. */
export interface CeldaAgregadaDto {
  categoria: string;
  becarios: number;
}

/** Ejecución presupuestaria de una moneda en los programas que financia el donante. */
export interface EjecucionMonedaDto {
  moneda: string;
  totalAportado: number;
  totalDesembolsado: number;
  porcentajeEjecucion: number;
}

/** Caso individual incluido porque el becario consintió para ese donante. */
export interface CasoIndividualConsentidoDto {
  becaId: string;
  programaBecaId: string;
  universidadAliadaId: string | null;
  carreraId: string | null;
  rangoIngresoFamiliar: string | null;
  ultimoPromedioAcademico: number | null;
  activa: boolean;
}

/** Reporte de impacto de un donante (`HU-33A`), agregado y anonimizado. */
export interface ReporteImpactoDonanteDto {
  donanteId: string;
  programasFinanciados: string[];
  numeroBecariosFinanciados: number;
  becariosActivos: number;
  becasFinalizadas: number;
  ejecucion: EjecucionMonedaDto[];
  distribucionPorCarrera: CeldaAgregadaDto[];
  distribucionPorUniversidad: CeldaAgregadaDto[];
  distribucionPorRangoIngreso: CeldaAgregadaDto[];
  promedioAcademicoGeneral: number | null;
  becariosConPromedio: number;
  casosIndividuales: CasoIndividualConsentidoDto[];
  fechaCorte: string;
  incluyeCasosIndividualesConConsentimiento?: boolean;
}

export type FormatoExportacionImpacto = "pdf" | "xlsx";

/** Archivo descargado con el sello institucional (`HU-33B`). */
export interface ArchivoExportadoImpacto {
  archivo: Blob;
  nombreArchivo: string;
  codigoVerificacion: string | null;
  hashSha256: string | null;
}

/** Constancia de un reporte exportado (`HU-33B`). */
export interface ExportacionImpactoDto {
  codigoVerificacion: string;
  donanteId: string;
  periodoAcademicoId: string | null;
  programaBecaId: string | null;
  formato: string;
  fechaGeneracion: string;
  fechaCorteDatos: string;
  hashSha256: string;
  tamanioBytes: number;
  numeroBecarios: number;
  incluyeCasosIndividuales: boolean;
  selloInstitucionalIncluido: boolean;
  generadoPorUsuarioId: string;
}

export interface FiltrosReporteImpacto {
  periodoId?: string | null;
  programaId?: string | null;
}

/** Consentimiento del becario para aparecer en el reporte de un donante (`HU-33A`). */
export interface ConsentimientoDto {
  id: string;
  becaId: string;
  donanteId: string;
  alcanceConsentimiento: string;
  fechaConsentimiento: string;
  vigente: boolean;
  fechaRevocacion: string | null;
}

export interface OtorgarConsentimientoRequest {
  becaId: string;
  donanteId: string;
  alcanceConsentimiento: string;
}

// ============================================================================
// RF-36 — Exportación para auditorías externas
// ============================================================================

export type FormatoResumenAuditoria = "PDF" | "XLSX";

/** Plantilla de parámetros de exportación para entes externos (`HU-36A`). */
export interface PlantillaExportacionDto {
  id: string;
  nombrePlantilla: string;
  periodosAcademicosIds: string[];
  programasIds: string[];
  donantesIds: string[];
  universidadesIds: string[];
  incluirResumenFondosDesembolsados: boolean;
  incluirNominasBecarios: boolean;
  incluirRespaldosContables: boolean;
  formatoPreferido: FormatoResumenAuditoria | string;
  activa: boolean;
  creadoPorUsuarioId: string;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  version: number;
}

export interface PlantillaExportacionRequest {
  nombrePlantilla: string;
  periodosAcademicosIds: string[];
  programasIds: string[];
  donantesIds: string[];
  universidadesIds: string[];
  incluirResumenFondosDesembolsados: boolean;
  incluirNominasBecarios: boolean;
  incluirRespaldosContables: boolean;
  formatoPreferido: FormatoResumenAuditoria;
}

/** Neto desembolsado de una moneda dentro de un paquete. */
export interface NetoMoneda {
  moneda: string;
  neto: number;
}

/** ZIP descargado con su código de verificación y huella (`HU-36B`). */
export interface PaqueteAuditoriaDescargado {
  archivo: Blob;
  nombreArchivo: string;
  codigoVerificacion: string | null;
  hashSha256: string | null;
  netoPorMoneda: NetoMoneda[];
}

/** Constancia de un paquete de auditoría externa (`HU-36B`). */
export interface PaqueteAuditoriaDto {
  codigoVerificacion: string;
  plantillaId: string;
  periodosAcademicosIds: string[];
  formatoResumen: string;
  fechaCorteDatos: string;
  verificado2FAEnSolicitud: boolean;
  sumatoriaDesembolsosVerificada: boolean;
  netoDesembolsadoPorMoneda: string;
  numeroMovimientos: number;
  numeroBecarios: number;
  hashSha256: string;
  tamanioBytes: number;
  generadoPorUsuarioId: string;
  fechaGeneracion: string;
}

/** Último corte financiero publicado para el programa (RF-23). */
export interface ReporteFinancieroPrograma {
  liberadoRevocadas: number;
  corte: {
    eventoId: string;
    programaBecaId: string;
    version: number;
    fechaCorte: string;
    periodoAcademicoId: string;
    moneda: string;
    tipoOperacion: string;
    tipoCierre: string | null;
    monto: number;
    presupuestoTotalAsignado: number;
    montoDesembolsadoEjecutado: number;
    comprometidoOfertasPendientes: number;
    comprometidoBecasActivas: number;
    comprometidoBecasSuspendidas: number;
    reservasRenovacionEnCurso: number;
    presupuestoDisponible: number;
    presupuestoReservado: number;
    comprometido: number;
    ofertasPendientes: number;
    becasActivas: number;
    becasSuspendidas: number;
    reservasRenovacion: number;
    cupoTotal: number;
    cuposOcupadosActivos: number;
    cuposSuspendidos: number;
    cuposRetenidosEnOfertas: number;
    cuposDisponibles: number;
  };
}
