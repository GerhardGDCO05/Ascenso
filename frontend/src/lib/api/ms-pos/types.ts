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
