// ============================================================================
// Contratos TypeScript de la gestión de becas (MS-BEC)
// - DTOs, requests y enums reales tomados de los controladores de
//   Apps/services/ms-becas/Ascenso.Becas.Api/Controllers/v1.
// - Contratos planificados (listados generales, panel, reportes y
//   configuración) quedan tipados para consumirse cuando el servicio los
//   publique; la UI los trata como pendientes ante 404/405/501.
// ============================================================================

export type EstadoBeca =
  | "OTORGADA"
  | "ACTIVA"
  | "SUSPENDIDA"
  | "RENOVADA"
  | "CONCLUIDA"
  | "REVOCADA";

export type TipoCierreBeca =
  | "OFERTA_RECHAZADA"
  | "OFERTA_EXPIRADA"
  | "OFERTA_ANULADA"
  | "REVOCACION_DEFINITIVA";

export type EstadoOferta =
  | "PENDIENTE_RESPUESTA"
  | "ACEPTADA"
  | "RECHAZADA_POR_POSTULANTE"
  | "EXPIRADA"
  | "ANULADA_POR_COORDINACION";

export type EstadoCompromiso =
  | "PENDIENTE_CARGA"
  | "EN_REVISION"
  | "APROBADO"
  | "RECHAZADO";

export type EstadoRenovacion =
  | "SOLICITADA_EN_CURSO"
  | "APROBADA"
  | "RECHAZADA"
  | "EXPIRADA_CONCLUIDA";

export type EstadoPausa =
  | "SOLICITADA"
  | "EN_REVISION"
  | "APROBADA_ACTIVA"
  | "RECHAZADA"
  | "REACTIVADA";

export type TipoPausa = "PAUSA" | "APLAZAMIENTO";

export type EstadoReporteAcademico =
  | "ENTREGADO"
  | "EN_REVISION"
  | "APROBADO"
  | "RECHAZADO";

export type EstadoMatricula = "MATRICULADO" | "NO_MATRICULADO" | "RETIRADO";

export type FuenteReporte = "BECARIO" | "UNIVERSIDAD";

export type ConsecuenciaPermanencia =
  | "LLAMADO_ATENCION"
  | "SUSPENSION"
  | "REVOCACION";

export type EstadoConsecuencia =
  | "PENDIENTE_CONFIRMACION"
  | "CONFIRMADA"
  | "RECHAZADA";

export type TipoCondicionPermanencia =
  | "PROMEDIO_MINIMO"
  | "MATERIAS_MINIMAS_APROBADAS"
  | "MAXIMO_MATERIAS_REPROBADAS"
  | "HORAS_SERVICIO_POR_PERIODO";

export type EstadoDesembolso =
  | "PROGRAMADO"
  | "EN_PROCESO"
  | "PAGADO_CONFIRMADO"
  | "FALLIDO"
  | "DEVUELTO"
  | "SUSPENDIDO"
  | "CANCELADO";

export type EstadoPlanDesembolso =
  | "PROGRAMADO"
  | "SUSPENDIDO"
  | "COMPLETADO"
  | "CANCELADO";

export type FrecuenciaDesembolso = "MENSUAL" | "SEMESTRAL";

export type DestinatarioPago = "BECARIO" | "INSTITUCION";

export type MetodoPago = "TRANSFERENCIA_BANCARIA";

export type TipoCuentaBancaria = "AHORRO" | "CORRIENTE";

export type TipoEntidadHistorial = "BECA" | "OFERTA_BECA" | "COMPROMISO_BECARIO";

export type TipoIncidenciaDesembolso =
  | "FALLO_BANCARIO"
  | "DEVOLUCION_BANCARIA";

export type EstadoIncidencia = "ABIERTA" | "RESUELTA";

export type TipoSuspensionBeca =
  | "MANUAL"
  | "INCUMPLIMIENTO_ACADEMICO"
  | "PAUSA_APLAZAMIENTO";

export type EstadoDatosPago = "ACTIVO" | "REEMPLAZADO";

export type EstadoSuspension = "VIGENTE" | "LEVANTADA";

/** Respuesta estándar paginada acordada para consultas generales planificadas. */
export interface PaginadoResponse<T> {
  items: T[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
}

// --------------------------- Becas ---------------------------

export interface PoliticaCoberturaDto {
  modalidad: string;
  porcentajeCobertura: number;
  montoFijoPeriodo: number;
  moneda: string;
}

export interface CondicionesPermanenciaDto {
  promedioMinimoRenovacion: number;
  materiasMinimasAprobadas: number;
  maximoMateriasReprobadas: number;
  horasServicioPorPeriodo: number;
  consecuenciaIncumplimiento: ConsecuenciaPermanencia | string;
}

export interface HistorialEstadoBecaDto {
  historialId: string;
  tipoEntidad: TipoEntidadHistorial | string;
  estadoBecaAnterior: EstadoBeca | string | null;
  estadoBecaNuevo: EstadoBeca | string | null;
  estadoOfertaAnterior: EstadoOferta | string | null;
  estadoOfertaNuevo: EstadoOferta | string | null;
  estadoCompromisoAnterior: EstadoCompromiso | string | null;
  estadoCompromisoNuevo: EstadoCompromiso | string | null;
  fechaCambio: string;
  usuarioAutorId: string;
  motivo: string;
  justificacionDetallada: string | null;
  estadoTerminalIrreversible: boolean;
}

export interface CompromisoBecarioDto {
  compromisoId: string;
  becaId: string;
  estado: EstadoCompromiso | string;
  numeroIntentoCarga: number;
  urlPlantillaGenerada: string | null;
  urlPdfFirmado: string | null;
  fechaCargaFirma: string | null;
  observacionesRevision: string | null;
  revisadoPorCoordinadorId: string | null;
  fechaRevision: string | null;
}

export interface OfertaBecaDto {
  ofertaId: string;
  becaId: string;
  postulacionId: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  periodoAcademicoId: string;
  estado: EstadoOferta | string;
  montoOfertaPorPeriodo: number;
  montoTotalEstimadoDuracion: number;
  duracionPeriodos: number;
  condicionesSnapshot: CondicionesPermanenciaDto;
  urlCartaPdf: string;
  fechaEmision: string;
  fechaVencimientoAceptacion: string;
  fechaRespuesta: string | null;
  motivoRechazoOAnulacion: string | null;
}

export interface OfertaResumenDto {
  ofertaId: string;
  becaId: string;
  codigoBeca: string;
  postulacionId: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  periodoAcademicoId: string;
  estado: EstadoOferta | string;
  montoOfertaPorPeriodo: number;
  montoTotalEstimadoDuracion: number;
  duracionPeriodos: number;
  condicionesSnapshot: CondicionesPermanenciaDto;
  urlCartaPdf: string;
  fechaEmision: string;
  fechaVencimientoAceptacion: string;
  fechaRespuesta: string | null;
  motivoRechazoOAnulacion: string | null;
}

export interface BecaDto {
  becaId: string;
  codigoBeca: string;
  postulanteEstudianteId: string;
  postulacionOrigenId: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  convocatoriaOrigenId: string;
  periodoVigenteActualId: string;
  periodosCursados: number;
  duracionTotalPeriodos: number;
  estado: EstadoBeca | string;
  tipoCierre: TipoCierreBeca | string | null;
  coberturaAplicada: PoliticaCoberturaDto;
  montoComprometidoPeriodoActual: number;
  montoDesembolsadoPeriodoActual: number;
  permiteAcumulacion: boolean;
  requiereCompromisoFirmado: boolean;
  compromisoFirmadoAprobado: boolean;
  habilitadaParaDesembolso: boolean;
  fechaOtorgamiento: string;
  fechaActivacion: string | null;
  fechaConclusionORevocacion: string | null;
  oferta: OfertaBecaDto | null;
  compromiso: CompromisoBecarioDto | null;
  suspensionVigente?: {
    tipoSuspension?: TipoSuspensionBeca;
    suspensionId: string;
    motivoSuspension: string;
    requisitosParaReanudar: string;
    fechaInicio: string;
    fechaRevisionProgramada: string | null;
    esIndefinida: boolean;
  } | null;
  historial: HistorialEstadoBecaDto[];
}

export interface BecaResumenDto {
  becaId: string;
  codigoBeca: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  postulacionOrigenId: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  periodoVigenteActualId: string;
  periodosCursados: number;
  duracionTotalPeriodos: number;
  estado: EstadoBeca | string;
  coberturaModalidad: string;
  porcentajeCobertura: number;
  montoComprometidoPeriodoActual: number;
  montoDesembolsadoPeriodoActual: number;
  requiereCompromisoFirmado: boolean;
  compromisoFirmadoAprobado: boolean;
  compromisoId: string | null;
  estadoCompromiso: EstadoCompromiso | string | null;
  habilitadaParaDesembolso: boolean;
  fechaOtorgamiento: string;
  fechaActivacion: string | null;
  fechaConclusionORevocacion: string | null;
}

export interface BecaActivaDto {
  becaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: string;
  modalidadCobertura: string;
  porcentajeCobertura: number;
  montoFijoPeriodo: number;
  moneda: string;
  permiteAcumulacion: boolean;
}

export interface ConsultaBecasQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  estado?: string;
  estadoCompromiso?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
}

export type PaginaBecasDto = PaginadoResponse<BecaResumenDto>;

export interface SuspenderBecaRequest {
  motivo: string;
  requisitosParaReanudar: string;
  fechaInicio: string;
  fechaRevision?: string | null;
  esIndefinida: boolean;
  justificacion: string;
}

export interface ReanudarBecaRequest {
  justificacion: string;
}

export interface RevocarBecaRequest {
  justificacion: string;
  codigoOtp: string;
}

export interface CompromisoCargadoDto {
  compromisoId: string;
  numeroIntentoCarga: number;
  estado: EstadoCompromiso | string;
}

export interface RevisarCompromisoRequest {
  aprobar: boolean;
  observaciones?: string | null;
}

export interface CompromisoRevisadoDto {
  compromisoId: string;
  estado: EstadoCompromiso | string;
  habilitadaParaDesembolso: boolean;
}

// --------------------------- Ofertas ---------------------------

export interface EmitirOfertaRequest {
  postulacionId: string;
}

export interface OfertaEmitidaDto {
  ofertaId: string;
  becaId: string;
  estado: EstadoOferta | string;
  fechaVencimientoAceptacion: string;
}

export interface OfertaRespondidaDto {
  ofertaId: string;
  becaId: string;
  estadoOferta: EstadoOferta | string;
  estadoBeca: EstadoBeca | string;
}

export interface RechazarOfertaRequest {
  motivo?: string | null;
}

export interface AnularOfertaRequest {
  justificacion: string;
}

export interface ConsultaOfertasQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
  estado?: string;
}

export type PaginaOfertasDto = PaginadoResponse<OfertaResumenDto>;

// --------------------------- Otorgamiento ---------------------------

export interface PostulacionAdjudicableDto {
  postulacionId: string;
  adjudicable: boolean;
  programaBecaId: string | null;
  periodoAcademicoId: string | null;
  periodoCodigo: string | null;
  universidadAliadaId: string | null;
  carreraId: string | null;
  postulanteEstudianteId: string | null;
  convocatoriaOrigenId: string | null;
  motivoNoAdjudicable: string | null;
  becaId?: string | null;
  ofertaId?: string | null;
  estadoOferta?: EstadoOferta | string | null;
}

export interface ConsultaAdjudicablesQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
  resultado?: string;
}

export type PaginaAdjudicablesDto = PaginadoResponse<PostulacionAdjudicableDto>;

// --------------------------- Desembolsos ---------------------------

export interface CuotaProgramadaRequest {
  numeroCuota: number;
  fechaProgramada: string;
  monto: number;
}

export interface ProgramarCalendarioRequest {
  periodoAcademicoId: string;
  frecuencia: FrecuenciaDesembolso;
  destinatario: DestinatarioPago;
  montoMaximoAprobadoPeriodo: number;
  fechaInicio: string;
  fechaFin: string;
  cuotas: CuotaProgramadaRequest[];
}

export interface CalendarioDesembolsoDto {
  id: string;
  becaId: string;
  periodoAcademicoId: string;
  frecuencia: FrecuenciaDesembolso | string;
  destinatario: DestinatarioPago | string;
  montoMaximoAprobadoPeriodo: number;
  sumaCuotasProgramadas: number;
  numeroCuotas: number;
  estado: EstadoPlanDesembolso | string;
}

export interface DesembolsoDto {
  id: string;
  calendarioId: string;
  numeroCuota: number;
  montoProgramado: number;
  montoEjecutado: number | null;
  fechaProgramada: string;
  estado: EstadoDesembolso | string;
  esVigente: boolean;
  desembolsoOrigenReintentoId: string | null;
}

export interface ActualizarDatosPagoRequest {
  nombreBanco: string;
  codigoBanco: string;
  tipoCuenta: TipoCuentaBancaria;
  numeroCuenta: string;
  documentoTitular: string;
  codigoOtp: string;
}

export interface RegistrarEjecucionRequest {
  monto: number;
  fechaEjecucion: string;
  destinatario: DestinatarioPago;
  datosPagoBecarioId?: string | null;
  cuentaDestinoCifrada: string;
  metodoPago: MetodoPago;
  referenciaBancaria: string;
}

export interface RegistrarIncidenciaRequest {
  estado: Extract<EstadoDesembolso, "FALLIDO" | "DEVUELTO">;
  motivo: string;
  observacionBanco: string;
}

export interface ConfirmarDesembolsoRequest {
  codigoOtp: string;
}

export interface ConsultaDesembolsosQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  estado?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
  becaId?: string;
}

export interface DesembolsoListadoDto {
  id: string;
  calendarioId: string;
  becaId: string;
  codigoBeca: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  periodoAcademicoId: string;
  numeroCuota: number;
  totalCuotasCalendario: number;
  montoProgramado: number;
  montoEjecutado: number | null;
  fechaProgramada: string;
  fechaEjecucionEfectiva: string | null;
  destinatario: DestinatarioPago | string;
  metodoPago: string | null;
  referenciaBancaria: string | null;
  nombreBanco: string | null;
  estado: EstadoDesembolso | string;
  esVigente: boolean;
  desembolsoOrigenReintentoId: string | null;
  observacionIncidenciaBancaria: string | null;
  incidenciaAbiertaId: string | null;
}

export interface DatosPagoResumenDto {
  datosPagoBecarioId: string;
  becaId: string;
  nombreBanco: string;
  codigoBanco: string;
  tipoCuenta: TipoCuentaBancaria | string;
  documentoTitular: string;
  estado: EstadoDatosPago | string;
  fechaRegistro: string;
}

export type PaginaDesembolsosDto = PaginadoResponse<DesembolsoListadoDto>;

// --------------------------- Renovaciones ---------------------------

export interface SolicitudRenovacionDto {
  id: string;
  becaId: string;
  periodoOrigenId: string;
  periodoSolicitadoId: string;
  fechaLimiteVentanaRenovacion: string;
  estado: EstadoRenovacion;
  montoSolicitado: number;
  montoReservadoRenovacion: number;
  reservaPresupuestoId: string | null;
  motivoDecision: string | null;
  fechaDecision: string | null;
}

export interface PaginaRenovacionesDto {
  pagina: number;
  tamano: number;
  total: number;
  elementos: SolicitudRenovacionDto[];
}

export interface SolicitarRenovacionRequest {
  periodoSolicitadoId: string;
  montoSolicitado: number;
}

export interface EvaluarRenovacionRequest {
  aprobar: boolean;
  motivoDecision: string;
}

export interface RenovacionResumenDto {
  id: string;
  becaId: string;
  codigoBeca: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  periodoOrigenId: string;
  periodoSolicitadoId: string;
  fechaSolicitud: string;
  fechaLimiteVentanaRenovacion: string;
  cumpleRendimientoAcademico: boolean;
  tienePresupuestoDisponible: boolean;
  estado: EstadoRenovacion;
  montoSolicitado: number;
  montoReservadoRenovacion: number;
  reservaPresupuestoId: string | null;
  motivoDecision: string | null;
  fechaDecision: string | null;
}

export interface ConsultaRenovacionesQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  estado?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
  becaId?: string;
}

// --------------------------- Pausas ---------------------------

export interface SolicitarPausaRequest {
  tipoPausa: TipoPausa;
  motivo: string;
  fechaInicio: string;
  fechaFinEstimada: string;
  duracionPeriodosSolicitada: number;
  archivo: File;
  /** Si se omite, el servicio calcula el SHA-256 del archivo antes de enviarlo. */
  hashSha256?: string;
}

export interface PausaCreadaResponse {
  pausaId: string;
  numeroSolicitud: string;
}

export interface EvaluarPausaRequest {
  aprobar: boolean;
  justificacionDictamen: string;
  fechaRevisionObligatoria?: string | null;
}

export interface PausaEvaluadaResponse {
  pausaId: string;
  aprobada: boolean;
  suspensionDesembolsoId: string | null;
}

export interface ReactivarPausaRequest {
  reporteAcademicoId: string;
  justificacion: string;
}

export interface PausaReactivadaResponse {
  pausaId: string;
  suspensionDesembolsoId: string;
}

export interface PausaResumenDto {
  pausaId: string;
  numeroSolicitud: string;
  becaId: string;
  codigoBeca: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  programaBecaId: string;
  nombrePrograma: string | null;
  tipoPausa: TipoPausa | string;
  motivo: string;
  justificacionDictamen: string | null;
  fechaInicio: string;
  fechaFinEstimada: string;
  fechaFinReal: string | null;
  fechaRevisionObligatoria: string | null;
  duracionPeriodosSolicitada: number;
  estado: EstadoPausa | string;
  urlSoportePdf: string;
  tamanioDocumentoSoporteBytes: number;
  requisitosReactivacion: string | null;
  suspensionDesembolsoId: string | null;
  reporteAcademicoReactivacionId: string | null;
  fechaSolicitud: string;
  fechaAprobacion: string | null;
}

export interface ConsultaPausasQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  estado?: string;
  tipoPausa?: string;
  programaBecaId?: string;
  becaId?: string;
}

export type PaginaPausasDto = PaginadoResponse<PausaResumenDto>;

// --------------------------- Seguimiento académico ---------------------------

export interface CondicionPermanenciaEvaluadaDto {
  condicion: TipoCondicionPermanencia;
  valorRequerido: string;
  valorObtenido: string;
  cumple: boolean;
}

export interface EvaluacionPermanenciaDto {
  id: string;
  reporteAcademicoId: string;
  becaId: string;
  fechaEvaluacion: string;
  cumpleCondiciones: boolean;
  detalleCondiciones: CondicionPermanenciaEvaluadaDto[];
  consecuenciaRecomendada: ConsecuenciaPermanencia | null;
  consecuenciaAplicada: ConsecuenciaPermanencia | null;
  estadoConfirmacion: EstadoConsecuencia;
  motivoDecision: string | null;
  siguientePasoBecario: string | null;
  evaluadoPorCoordinadorId: string | null;
}

export interface ReporteAcademicoDto {
  id: string;
  becaId: string;
  periodoAcademicoId: string;
  promedioPeriodo: number;
  materiasAprobadas: number;
  materiasReprobadas: number;
  materiasCursando: number;
  creditosAprobados: number;
  horasServicioCumplidas: number | null;
  estadoMatricula: EstadoMatricula;
  urlComprobanteNotasFirebase: string;
  hashComprobanteSha256: string;
  tamanioComprobanteBytes: number;
  tipoMimeComprobante: string;
  fuenteEntrega: FuenteReporte;
  universidadAliadaId: string;
  fechaEntrega: string;
  fechaLimitePeriodo: string;
  entregaTardia: boolean;
  estado: EstadoReporteAcademico;
  revisadoPorUsuarioId: string | null;
  fechaRevision: string | null;
  evaluacion: EvaluacionPermanenciaDto | null;
}

export interface RegistrarReporteAcademicoRequest {
  periodoAcademicoId: string;
  promedioPeriodo: number;
  materiasAprobadas: number;
  materiasReprobadas: number;
  materiasCursando: number;
  creditosAprobados: number;
  estadoMatricula: EstadoMatricula;
  universidadAliadaId: string;
  archivo: File;
  /** Si se omite, el servicio calcula el SHA-256 del archivo antes de enviarlo. */
  hashSha256?: string;
  horasServicioCumplidas?: number | null;
  archivoServicio?: File | null;
  urlComprobanteServicio?: string | null;
  hashComprobanteServicioSha256?: string | null;
}

export interface AplicarConsecuenciaRequest {
  codigoOtp?: string | null;
}

export interface ConfirmarEvaluacionRequest {
  confirmar: boolean;
  motivoDecision: string;
  siguientePasoBecario: string;
}

export interface ReporteAcademicoResumenDto extends ReporteAcademicoDto {
  codigoBeca: string;
  postulanteEstudianteId: string;
  numeroDocumentoEstudiante: string;
  programaBecaId: string;
  nombrePrograma: string | null;
}

export interface ConsultaReportesAcademicosQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  programaBecaId?: string;
  periodoAcademicoId?: string;
  becaId?: string;
  estado?: string;
}

export type PaginaReportesAcademicosDto = PaginadoResponse<ReporteAcademicoResumenDto>;

// --------------------------- Historial unificado (planificado) ---------------------------

export interface HistorialEventoDto {
  historialId: string;
  becaId: string;
  codigoBeca?: string | null;
  tipoEntidad: TipoEntidadHistorial | string;
  estadoBecaAnterior?: EstadoBeca | string | null;
  estadoBecaNuevo?: EstadoBeca | string | null;
  estadoOfertaAnterior?: EstadoOferta | string | null;
  estadoOfertaNuevo?: EstadoOferta | string | null;
  estadoCompromisoAnterior?: EstadoCompromiso | string | null;
  estadoCompromisoNuevo?: EstadoCompromiso | string | null;
  fechaCambio: string;
  usuarioAutorId: string;
  motivo: string;
  justificacionDetallada?: string | null;
  estadoTerminalIrreversible: boolean;
}

export interface ConsultaHistorialQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  becaId?: string;
  tipoEntidad?: string;
  periodoAcademicoId?: string;
}

export type PaginaHistorialBecasDto = PaginadoResponse<HistorialEventoDto>;

// --------------------------- Historial longitudinal (MS-AUD: RF-18 / RF-28) ---------------------------

/** Respuesta paginada real de MS-AUD (`PaginaResultado<T>`). */
export interface PaginaResultadoAuditoriaDto<T> {
  elementos: T[];
  pagina: number;
  tamanoPagina: number;
  totalElementos: number;
  totalPaginas: number;
}

/** Beca de una persona con su último estado conocido (`EstadoBecaDto`). */
export interface EstadoBecaAuditoriaDto {
  postulanteEstudianteId: string;
  becaId: string;
  cadenaBecaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estadoActual: EstadoBeca | string;
  fechaUltimoCambio: string;
}

/** Hecho cronológico en la línea de tiempo del historial (`HechoHistorialDto`). */
export interface HechoHistorialAuditoriaDto {
  fechaHecho: string;
  tipoEntidad: TipoEntidadHistorial | string;
  entidadReferenciaId: string;
  becaId: string;
  cadenaBecaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estadoAnterior: string | null;
  estadoNuevo: string;
  motivoJustificado: string;
  estadoTerminalIrreversible: boolean;
  usuarioAutorId: string;
  operacionConOtp: boolean;
}

/** Periodo en el que una persona registra más de una beca activa (`AlertaDobleBeneficioDto`). */
export interface AlertaDobleBeneficioAuditoriaDto {
  periodoAcademicoId: string;
  becaIds: string[];
  programaBecaIds: string[];
}

/** Ficha integral de historial de una persona (`FichaHistorialDto`). */
export interface FichaHistorialAuditoriaDto {
  postulanteEstudianteId: string;
  becas: EstadoBecaAuditoriaDto[];
  hechos: PaginaResultadoAuditoriaDto<HechoHistorialAuditoriaDto>;
  alertasDobleBeneficio: AlertaDobleBeneficioAuditoriaDto[];
  tieneConflictoDobleBeneficio: boolean;
}

export interface ConsultaBecariosHistorialQuery {
  programaId?: string;
  periodoId?: string;
  pagina?: number;
  tamanoPagina?: number;
}

export interface ConsultaFichaHistorialQuery {
  periodoId?: string;
  pagina?: number;
  tamanoPagina?: number;
}

export interface ConsultaMiHistorialQuery {
  pagina?: number;
  tamanoPagina?: number;
}

// --------------------------- Panel (planificado) ---------------------------

export interface PanelBecasKpisDto {
  becasActivas: number;
  porRenovar: number;
  desembolsosPendientes: number;
  becasPausadas: number;
  proximasAVencer: number;
  alertasIntegracion: number;
  actualizadoEn?: string | null;
}

export interface ActividadRecienteBecaDto {
  historialId: string;
  becaId: string;
  codigoBeca?: string | null;
  tipoEvento: string;
  descripcion: string;
  fecha: string;
  actor?: string | null;
}

export interface PanelBecasDto {
  kpis: PanelBecasKpisDto;
  actividadReciente: ActividadRecienteBecaDto[];
}

// --------------------------- Reportes operativos (planificados) ---------------------------

export interface ReporteBecaCatalogoDto {
  id: string;
  nombre: string;
  tipo: string;
  descripcion?: string | null;
  periodoAcademicoId?: string | null;
  ultimaGeneracion?: string | null;
  registros?: number | null;
  estado?: string | null;
}

export interface GenerarReporteBecaRequest {
  tipo: string;
  periodoAcademicoId?: string | null;
  programaBecaId?: string | null;
  formato?: "CSV" | "PDF" | "XLSX";
}

export interface ReporteGeneradoDto {
  id: string;
  nombre: string;
  tipo: string;
  estado: string;
  fechaGeneracion: string;
  registros: number;
  urlDescarga?: string | null;
}

export interface ConsultaReportesBecasQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  tipo?: string;
  periodoAcademicoId?: string;
}

export type PaginaReportesBecasDto = PaginadoResponse<ReporteBecaCatalogoDto>;

// --------------------------- Configuración (planificado) ---------------------------

export type TipoConfiguracionBeca =
  | "PARAMETRO"
  | "REGLA"
  | "ESTADO"
  | "CONDICION";

export interface ConfiguracionBecaItemDto {
  id: string;
  nombre: string;
  descripcion?: string | null;
  tipo: TipoConfiguracionBeca | string;
  origen: string;
  valor: string;
  vigenteDesde?: string | null;
  vigenteHasta?: string | null;
  activo: boolean;
}

export interface ConsultaConfiguracionQuery {
  pagina?: number;
  tamanoPagina?: number;
  busqueda?: string;
  tipo?: string;
  origen?: string;
}

export type PaginaConfiguracionBecasDto = PaginadoResponse<ConfiguracionBecaItemDto>;
