// ============================================================================
// Contratos TypeScript 1:1 con los DTOs, Requests y Enums reales de
// Apps/services/ms-postulaciones (RF-07 Rúbricas y RF-06 Comités/Asignaciones)
// ============================================================================

export type EstadoRubrica = "BORRADOR" | "PUBLICADA" | "BLOQUEADA";
export type MotivoBloqueoRubrica = "INICIO_EVALUACION" | "PRIMERA_CALIFICACION";
export type TipoEvaluador = "INTERNO" | "EXTERNO";
export type RolMiembroComite = "JEFATURA" | "EVALUADOR";
export type EstadoAsignacionEvaluacion =
  | "PENDIENTE"
  | "EN_PROGRESO"
  | "COMPLETADA"
  | "REASIGNADA_POR_CONFLICTO";
export type EstadoEvaluacion =
  | "BORRADOR"
  | "ENVIADA_DEFINITIVA"
  | "INVALIDADA_POR_CONFLICTO";
export type RolConflicto = "EVALUADOR" | "COORDINADOR";
export type EstadoSeguimientoConflictoInteres =
  | "REEMPLAZADO"
  | "REEMPLAZO_PENDIENTE"
  | "DELEGACION_PENDIENTE"
  | "DELEGADO";
export type TipoDelegado = "COORDINADOR" | "DIRECCION";

// --------------------------- Paginación MS-POS ---------------------------

export interface PaginaPosDto<T> {
  items: T[];
  pagina: number;
  tamano: number;
  total: number;
}

// --------------------------- RF-07: Rúbricas ---------------------------

export interface CriterioEvaluacionDto {
  id: string;
  nombre: string;
  descripcion: string;
  pesoPorcentual: number;
  puntajeMinimo: number;
  puntajeMaximo: number;
  orden: number;
}

export interface RubricaDto {
  id: string;
  programaBecaId: string;
  convocatoriaId: string;
  nombre: string;
  estado: EstadoRubrica | string;
  fechaPublicacion: string | null;
  criterios: CriterioEvaluacionDto[];
  sumaPesos: number;
  diferenciaPara100: number;
  motivoBloqueo: MotivoBloqueoRubrica | string | null;
  fechaBloqueo: string | null;
  soloLectura: boolean;
  rubricaOrigenClonadaId?: string | null;
}

export interface CrearRubricaRequest {
  programaBecaId: string;
  convocatoriaId: string;
  nombre: string;
}

export interface GuardarCriterioRequest {
  nombre: string;
  descripcion: string;
  pesoPorcentual: number;
  puntajeMinimo: number;
  puntajeMaximo: number;
}

export interface ClonarRubricaRequest {
  convocatoriaDestinoId: string;
  programaBecaDestinoId?: string | null;
  nombre?: string | null;
}

// --------------------------- RF-06: Comités Evaluadores ---------------------------

export interface MiembroComiteDto {
  id: string;
  usuarioEvaluadorId: string;
  tipo: TipoEvaluador | string;
  rol: RolMiembroComite | string;
  fechaAsignacion: string;
  fechaDesvinculacion: string | null;
  activo: boolean;
}

export interface ComiteEvaluadorDto {
  id: string;
  programaBecaId: string;
  convocatoriaId: string;
  nombre: string;
  jefaturaUsuarioId: string;
  fechaConformacion: string;
  conformadoPorUsuarioId: string;
  activo: boolean;
  version: number;
  miembros: MiembroComiteDto[];
}

export interface CrearComiteEvaluadorRequest {
  programaBecaId: string;
  convocatoriaId: string;
  nombre: string;
  jefaturaUsuarioId: string;
}

export interface AgregarMiembroComiteRequest {
  usuarioEvaluadorId: string;
  tipo: TipoEvaluador;
}

// --------------------------- RF-06: Asignaciones y Excepción ---------------------------

export interface CargaEvaluadorDto {
  miembroComiteId: string;
  usuarioEvaluadorId: string;
  tipo: TipoEvaluador | string;
  rol: RolMiembroComite | string;
  asignacionesAbiertas: number;
}

export interface AsignacionEvaluacionDto {
  id: string;
  comiteEvaluadorId: string;
  convocatoriaId: string;
  postulacionId: string;
  miembroComiteId: string;
  usuarioEvaluadorId: string;
  estado: EstadoAsignacionEvaluacion | string;
  fechaAsignacion: string;
  fechaLimiteEvaluacion: string;
  version: number;
}

export interface AsignacionesPostulacionDto {
  postulacionId: string;
  asignaciones: AsignacionEvaluacionDto[];
}

export interface AsignarEvaluadoresManualRequest {
  comiteId: string;
  postulacionId: string;
  fechaLimiteEvaluacion: string;
  usuariosEvaluadoresIds: string[];
  cantidadEvaluadores?: undefined;
}

export interface AsignarEvaluadoresAutomaticoRequest {
  comiteId: string;
  postulacionId: string;
  fechaLimiteEvaluacion: string;
  cantidadEvaluadores: number;
  usuariosEvaluadoresIds?: undefined;
}

export type AsignarEvaluadoresPostulacionRequest =
  | AsignarEvaluadoresManualRequest
  | AsignarEvaluadoresAutomaticoRequest;

export interface ExcepcionEvaluadorUnicoDto {
  id: string;
  postulacionId: string;
  justificacion: string;
  usuarioAutorizadorId: string;
  fechaAutorizacion: string;
}

export interface AutorizarExcepcionEvaluadorUnicoRequest {
  justificacion: string;
}

export interface MiAsignacionDto {
  asignacionEvaluacionId: string;
  postulacionId: string;
  convocatoriaId: string;
  estado: EstadoAsignacionEvaluacion | string;
  fechaAsignacion: string;
  fechaLimiteEvaluacion: string;
  rubricaEvaluacionId: string | null;
}

// --------------------------- RF-08: Evaluaciones ---------------------------

export interface CalificacionCriterioDto {
  id: string;
  criterioEvaluacionId: string;
  puntajeAsignado: number;
  comentario: string | null;
}

export interface EvaluacionDto {
  id: string;
  asignacionEvaluacionId: string;
  postulacionId: string;
  convocatoriaId: string;
  rubricaEvaluacionId: string;
  estado: EstadoEvaluacion | string;
  fechaInicio: string;
  fechaEnvio: string | null;
  puntajeTotalPonderado: number | null;
  comentariosGenerales: string | null;
  calificaciones: CalificacionCriterioDto[];
  version: number;
}

export interface ResumenMiEvaluacionDto {
  evaluacionId: string;
  asignacionEvaluacionId: string;
  postulacionId: string;
  convocatoriaId: string;
  rubricaEvaluacionId: string;
  estado: EstadoEvaluacion | string;
  fechaInicio: string;
  fechaEnvio: string | null;
  puntajeTotalPonderado: number | null;
  cantidadCriteriosCalificados: number;
  version: number;
}

export interface EvaluacionSupervisionDto {
  id: string;
  asignacionEvaluacionId: string;
  postulacionId: string;
  convocatoriaId: string;
  rubricaEvaluacionId: string;
  evaluadorId: string;
  estado: EstadoEvaluacion | string;
  fechaInicio: string;
  fechaEnvio: string | null;
  puntajeTotalPonderado: number | null;
  comentariosGenerales: string | null;
  motivoInvalidacion: string | null;
  calificaciones: CalificacionCriterioDto[];
  version: number;
}

export interface EvaluacionesPostulacionDto {
  postulacionId: string;
  evaluaciones: EvaluacionSupervisionDto[];
}

export interface EvaluacionCoevaluadorDto {
  evaluacionId: string;
  rubricaEvaluacionId: string;
  estado: EstadoEvaluacion | string;
  fechaEnvio: string;
  puntajeTotalPonderado: number;
  comentariosGenerales: string | null;
  calificaciones: CalificacionCriterioDto[];
}

export interface EvaluacionesCoevaluadoresPostulacionDto {
  postulacionId: string;
  convocatoriaId: string;
  fechaCierreRevision: string;
  evaluaciones: EvaluacionCoevaluadorDto[];
}

export interface CalificacionCriterioRequest {
  criterioEvaluacionId: string;
  puntajeAsignado: number;
  comentario?: string | null;
}

export interface GuardarBorradorEvaluacionRequest {
  calificaciones: CalificacionCriterioRequest[];
  comentariosGenerales?: string | null;
}

// --------------------------- RF-39: Conflictos de Interés ---------------------------

export interface ConflictoInteresDto {
  id: string;
  postulacionId: string;
  convocatoriaId: string;
  usuarioDeclaranteId: string;
  rolDeclarante: RolConflicto | string;
  motivoJustificado: string;
  fechaDeclaracion: string;
  estadoSeguimiento: EstadoSeguimientoConflictoInteres | string;
  asignacionReasignadaId: string | null;
  asignacionReemplazoId: string | null;
  usuarioReemplazoDelegadoId: string | null;
  tipoDelegado: TipoDelegado | string | null;
  fechaDelegacion: string | null;
  irreversible: boolean;
  version: number;
}

export interface RegistrarConflictoInteresRequest {
  motivoJustificado: string;
  rolDeclarante: RolConflicto;
}

export interface AsignarDelegadoConflictoInteresRequest {
  usuarioDelegadoId: string;
  tipoDelegado: TipoDelegado;
}

// --------------------------- Auxiliares de selectores ---------------------------

export interface ProgramaAuxiliarOption {
  id: string;
  codigo: string;
  nombre: string;
  estado: string;
}

export interface ConvocatoriaAuxiliarOption {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  estado: string;
  origen: "ms-prg" | "ms-pos";
}

// --------------------------- RF-09 y RF-10: Consolidación, Ranking y Lista de Espera ---------------------------

export type EstadoRanking = "PROVISIONAL" | "CONFIRMADO";
export type ClasificacionRanking = "DENTRO_DE_CUPO" | "LISTA_DE_ESPERA";
export type TipoCasoLimite =
  | "EMPATE_POR_CUPO"
  | "EMPATE_POR_PRESUPUESTO"
  | "CASO_LIMITE_PRESUPUESTARIO";
export type EstadoListaEspera = "EN_ESPERA" | "ELEGIBLE_POR_VACANTE" | "PROMOVIDA";

export interface ResultadoConsolidadoDto {
  id: string;
  convocatoriaId: string;
  postulacionId: string;
  excepcionEvaluadorUnico: boolean;
  justificacionEvaluadorUnico: string | null;
  autorizadorExcepcionId: string | null;
  cantidadEvaluacionesValidas: number;
  puntajeConsolidado: number;
  diferenciaEntreEvaluadores: number;
  umbralDiscrepanciaAplicado: number;
  alertaDiscrepancia: boolean;
  discrepanciaRevisada: boolean;
  comentarioRevisionDiscrepancia: string | null;
  revisadoPorUsuarioId: string | null;
  fechaRevisionDiscrepancia: string | null;
  estadoConfirmacionRanking: EstadoRanking | string;
  fechaConsolidacion: string;
  version: number;
  posicionRanking: number | null;
  montoEstimadoBeca: number | null;
  clasificacion: ClasificacionRanking | string | null;
  fechaConfirmacionRanking: string | null;
  confirmadoPorUsuarioId: string | null;
  tipoCasoLimite: TipoCasoLimite | string | null;
  seleccionadoEnCasoLimite: boolean | null;
  justificacionDesempateCasoLimite: string | null;
  decididoPorUsuarioId: string | null;
  fechaDecisionCasoLimite: string | null;
}

export interface NotaEvaluacionIndividualDto {
  evaluacionId: string;
  asignacionEvaluacionId: string;
  evaluadorId: string;
  puntajeTotalPonderado: number;
  fechaEnvio: string;
  comentariosGenerales: string | null;
}

export interface DetalleResultadoConsolidadoDto extends ResultadoConsolidadoDto {
  evaluaciones: NotaEvaluacionIndividualDto[];
}

export interface DisponibilidadRankingDto {
  programaBecaId: string;
  cuposAsignadosConvocatoria: number;
  cuposDisponiblesPrograma: number;
  cuposDisponiblesEfectivos: number;
  presupuestoDisponibleBruto: number;
  presupuestoComprometidoRenovaciones: number;
  presupuestoDisponibleEfectivo: number;
  moneda: string;
}

export interface ElementoRankingDto {
  resultadoConsolidadoId: string;
  postulacionId: string;
  posicionRanking: number;
  puntajeConsolidado: number;
  montoEstimadoBeca: number;
  clasificacion: ClasificacionRanking | string;
  empatadoEnLineaDeCorte: boolean;
  alertaDiscrepancia: boolean;
  discrepanciaRevisada: boolean;
  afectaAdvertenciaDiscrepanciaEnCorte: boolean;
  excepcionEvaluadorUnico: boolean;
  fechaConsolidacion: string;
  tipoCasoLimite: TipoCasoLimite | string | null;
  seleccionadoEnCasoLimite: boolean | null;
  justificacionDesempateCasoLimite: string | null;
  decididoPorUsuarioId: string | null;
  fechaDecisionCasoLimite: string | null;
  casoLimiteResuelto: boolean;
}

export interface RankingConvocatoriaDto {
  convocatoriaId: string;
  estadoRanking: EstadoRanking | string;
  fechaConfirmacionRanking: string | null;
  confirmadoPorUsuarioId: string | null;
  disponibilidad: DisponibilidadRankingDto | null;
  totalPostulantes: number;
  totalDentroDeCupo: number;
  totalListaDeEspera: number;
  montoTotalDentroDeCupo: number;
  tieneEmpateEnLineaDeCorte: boolean;
  puntajeEmpateEnLineaDeCorte: number | null;
  postulacionesEmpatadasEnCorte: string[];
  tieneAdvertenciaDiscrepanciasEnCorte: boolean;
  cantidadDiscrepanciasSinRevisarEnCorte: number;
  postulacionesConDiscrepanciaSinRevisarEnCorte: string[];
  elementos: PaginaPosDto<ElementoRankingDto>;
  tieneCasoLimiteActivo: boolean;
  tipoCasoLimiteActivo: TipoCasoLimite | string | null;
  postulacionesEnCasoLimiteActivo: string[] | null;
  cuposDisponiblesEnCasoLimite: number | null;
  presupuestoDisponibleEnCasoLimite: number | null;
  tieneCasoLimiteResuelto: boolean;
  tieneDecisionCasoLimiteInvalidaPorDisponibilidad: boolean;
}

export interface EntradaListaEsperaDto {
  id: string;
  convocatoriaId: string;
  programaBecaId: string;
  postulacionId: string;
  posicionOrden: number;
  montoEstimadoBecaSnapshot: number;
  estado: EstadoListaEspera | string;
  fechaIngreso: string;
  fechaElegibilidad: string | null;
  fechaPromocion: string | null;
  promovidoPorUsuarioId: string | null;
  motivoPromocion: string | null;
  version: number;
}

export interface ListaEsperaConvocatoriaDto {
  convocatoriaId: string;
  totalEnListaEspera: number;
  totalEnEspera: number;
  totalElegiblesPorVacante: number;
  totalPromovidas: number;
  entradas: PaginaPosDto<EntradaListaEsperaDto>;
}

export interface PromocionListaEsperaDto {
  entrada: EntradaListaEsperaDto;
  disponibilidadVerificada: DisponibilidadRankingDto;
  habilitadaParaAdjudicacion: boolean;
}

export interface RevisarDiscrepanciaConsolidacionRequest {
  comentario: string;
}

export interface ResolverCasoLimiteRankingRequest {
  postulacionesSeleccionadasIds: string[];
  justificacion: string;
}

export interface ConfirmarRankingConvocatoriaRequest {
  confirmarConAdvertenciaDiscrepancias: boolean;
}

export interface RegistrarVacanteLiberadaRequest {
  motivoVacante?: string | null;
}

export interface PromoverCandidatoListaEsperaRequest {
  motivoPromocion?: string | null;
}
