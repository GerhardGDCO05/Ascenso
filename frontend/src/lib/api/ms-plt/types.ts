export interface PermisoDto {
  id: string;
  codigo: string;
  nombre: string;
  descripcion: string;
  modulo: string;
  esSensible: boolean;
}

export interface RolResumenDto {
  id: string;
  codigo: string;
  nombre: string;
  descripcion: string;
  esSistema: boolean;
  exige2FA: boolean;
  activo: boolean;
  version: number;
  cantidadPermisos: number;
}

export interface RolDto {
  id: string;
  codigo: string;
  nombre: string;
  descripcion: string;
  esSistema: boolean;
  exige2FA: boolean;
  activo: boolean;
  version: number;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  permisosCodigos: string[];
}

export interface CrearRolRequest {
  codigo?: string | null;
  nombre: string;
  descripcion?: string | null;
  exige2FA: boolean;
  permisosCodigos: string[];
}

export interface ActualizarRolRequest {
  nombre: string;
  descripcion?: string | null;
  exige2FA: boolean;
  permisosCodigos: string[];
  versionEsperada?: number | null;
}

export interface ListaPaginadaPltDto<T> {
  elementos: T[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
}

export type TipoUsuarioCodigo = "INTERNO" | "ENLACE_INSTITUCIONAL";
export type TipoUsuarioValorSolicitud = 1 | 2;
export type EstadoUsuarioCodigo = "PENDIENTE_ACTIVACION" | "ACTIVO" | "INACTIVO";
export type EstadoUsuarioFiltroQuery = "PendienteActivacion" | "Activo" | "Inactivo";
export type AlcanceRolCodigo = "GLOBAL" | "PROGRAMA";

export interface AsignacionRolSolicitudDto {
  codigoRol: string;
  programaIds?: string[] | null;
}

export interface AsignacionRolDto {
  id: string;
  rolId: string;
  codigoRol: string;
  alcance: AlcanceRolCodigo;
  programaBecaId: string | null;
  fechaAsignacionUtc: string;
}

export interface UsuarioInternoResumenDto {
  id: string;
  nombres: string;
  apellidos: string;
  emailLogin: string;
  tipoUsuario: TipoUsuarioCodigo;
  estado: EstadoUsuarioCodigo;
  requiere2FA: boolean;
  version: number;
  rolesCodigos: string[];
  programaIds: string[];
}

export interface UsuarioInternoDto {
  id: string;
  personaId: string;
  nombres: string;
  apellidos: string;
  emailLogin: string;
  tipoDocumento: string | null;
  numeroDocumento: string | null;
  telefono: string | null;
  tipoUsuario: TipoUsuarioCodigo;
  estado: EstadoUsuarioCodigo;
  requiere2FA: boolean;
  keycloakSubjectId: string | null;
  ultimoAcceso: string | null;
  fechaDesactivacionUtc: string | null;
  motivoDesactivacion: string | null;
  version: number;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  asignaciones: AsignacionRolDto[];
  programaIds: string[];
}

export interface RegistrarUsuarioInternoPayload {
  nombres: string;
  apellidos: string;
  email: string;
  tipoUsuario: TipoUsuarioCodigo;
  solicitar2FA: boolean;
  asignaciones: AsignacionRolSolicitudDto[];
  tipoDocumento?: string | null;
  numeroDocumento?: string | null;
  telefono?: string | null;
}

export interface ActualizarAsignacionesUsuarioRequest {
  solicitar2FA: boolean;
  asignaciones: AsignacionRolSolicitudDto[];
  versionEsperada?: number | null;
}

export interface DesactivarUsuarioInternoRequest {
  motivo?: string | null;
  versionEsperada?: number | null;
}

export interface ActivarUsuarioInternoRequest {
  versionEsperada?: number | null;
}

export type EstadoPeriodoCodigo = "PROGRAMADO" | "VIGENTE" | "FINALIZADO";

export interface PeriodoAcademicoDto {
  id: string;
  codigo: string;
  nombre: string;
  ordenSecuencia: number;
  fechaInicio: string;
  fechaFin: string;
  estado: EstadoPeriodoCodigo;
  esActual: boolean;
  motivoUltimaExtension: string | null;
  version: number;
  fechaCreacionUtc: string;
  fechaUltimaModificacionUtc: string;
}

export interface CrearPeriodoAcademicoRequest {
  codigo: string;
  nombre: string;
  ordenSecuencia: number;
  fechaInicio: string;
  fechaFin: string;
}

export interface ActualizarPeriodoAcademicoRequest {
  codigo: string;
  nombre: string;
  ordenSecuencia: number;
  fechaInicio: string;
  fechaFin: string;
  motivo?: string | null;
  version: number;
}

export interface EstadoActivacionCalendarioDto {
  periodoVigenteActual: PeriodoAcademicoDto | null;
  siguientePeriodoProgramado: PeriodoAcademicoDto | null;
  requiereAlertaPreventiva: boolean;
  diasTranscurridosDesdeFechaInicio: number;
  fechaReferenciaServidor: string;
}

export interface ActivarPeriodoAcademicoRequest {
  confirmacionExplicita: boolean;
  versionEntrante: number;
  versionSaliente: number | null;
}

export interface ResultadoActivacionPeriodoDto {
  periodoActivado: PeriodoAcademicoDto;
  periodoFinalizado: PeriodoAcademicoDto | null;
}

// ============================================================================
// Mensajería contextual en tiempo real (RF-32.1 / RF-32.2 — MS-PLT)
// ============================================================================

export type EstadoConsultaCodigo = "ABIERTA" | "RESPONDIDA" | "CERRADA";
export type TipoReferenciaConsultaCodigo = "POSTULACION" | "BECA";

export interface MensajeConsultaDto {
  id: string;
  consultaId: string;
  usuarioRemitenteId: string;
  rolRemitente: string;
  contenido: string;
  leido: boolean;
  fechaEnvioUtc: string;
  fechaLecturaUtc: string | null;
}

export interface ConsultaResumenDto {
  id: string;
  tipoReferencia: TipoReferenciaConsultaCodigo;
  referenciaId: string;
  postulacionId: string | null;
  becaId: string | null;
  programaId: string;
  asunto: string;
  estado: EstadoConsultaCodigo;
  coordinadorAsignadoId: string | null;
  fechaUltimoMensajeUtc: string;
  fechaCreacionUtc: string;
  version: number;
}

export interface ConsultaDetalleDto {
  id: string;
  usuarioSolicitanteId: string;
  tipoReferencia: TipoReferenciaConsultaCodigo;
  referenciaId: string;
  postulacionId: string | null;
  becaId: string | null;
  programaId: string;
  asunto: string;
  estado: EstadoConsultaCodigo;
  coordinadorAsignadoId: string | null;
  fechaUltimoMensajeUtc: string;
  fechaCreacionUtc: string;
  version: number;
  mensajes: MensajeConsultaDto[];
}

export interface EstadoConsultaActualizadoDto {
  consultaId: string;
  estadoAnterior: EstadoConsultaCodigo;
  estadoActual: EstadoConsultaCodigo;
  fechaActualizacionUtc: string;
  version: number;
}

export interface ResultadoSincronizacionMensajesDto {
  consultaId: string;
  estadoActual: EstadoConsultaCodigo;
  version: number;
  mensajes: MensajeConsultaDto[];
}

export interface ConsultaBandejaEquipoDto {
  id: string;
  usuarioSolicitanteId: string;
  nombreSolicitante: string | null;
  tipoReferencia: TipoReferenciaConsultaCodigo;
  referenciaId: string;
  postulacionId: string | null;
  becaId: string | null;
  programaId: string;
  asunto: string;
  estado: EstadoConsultaCodigo;
  coordinadorAsignadoId: string | null;
  fechaUltimoMensajeUtc: string;
  fechaCreacionUtc: string;
  usuarioCierreId: string | null;
  fechaCierreUtc: string | null;
  tieneNotaInternaCierre: boolean;
  urlEntidadAsociada: string;
  version: number;
}

export interface ConsultaDetalleEquipoDto {
  id: string;
  usuarioSolicitanteId: string;
  nombreSolicitante: string | null;
  tipoReferencia: TipoReferenciaConsultaCodigo;
  referenciaId: string;
  postulacionId: string | null;
  becaId: string | null;
  programaId: string;
  asunto: string;
  estado: EstadoConsultaCodigo;
  coordinadorAsignadoId: string | null;
  fechaUltimoMensajeUtc: string;
  fechaCreacionUtc: string;
  usuarioCierreId: string | null;
  fechaCierreUtc: string | null;
  notaInternaCierre: string | null;
  urlEntidadAsociada: string;
  version: number;
  mensajes: MensajeConsultaDto[];
}

export interface CrearConsultaRequest {
  tipoReferencia: TipoReferenciaConsultaCodigo;
  referenciaId: string;
  programaId: string;
  asunto: string;
  mensajeInicial: string;
}

export interface EnviarMensajeConsultaRequest {
  contenido: string;
}

export interface ResponderConsultaEquipoRequest {
  contenido: string;
  versionEsperada?: number | null;
}

export interface CerrarConsultaEquipoRequest {
  versionEsperada?: number | null;
  notaInterna?: string | null;
}

// ============================================================================
// Comunicaciones, Bandeja de Notificaciones y Recordatorios del Comité (MS-PLT)
// ============================================================================

export type TipoHitoNotificacionCodigo =
  | "ASIGNACION_COMITE"
  | "RECORDATORIO_EVALUACION_COMITE"
  | "REPORTE_ACADEMICO_ENTREGADO"
  | "ALERTA_REPORTE_ACADEMICO_TARDIO"
  | "EVALUACION_PERMANENCIA_INCUMPLIMIENTO"
  | "CONSECUENCIA_PERMANENCIA_APLICADA"
  | "POSTULACION_RECIBIDA"
  | "DOCUMENTO_POSTULACION_RECHAZADO"
  | "SUBSANACION_DOCUMENTAL_REABIERTA"
  | "POSTULACION_ELEGIBLE"
  | "POSTULACION_NO_ELEGIBLE"
  | "OFERTA_BECA_EMITIDA"
  | "BECA_ACTIVADA"
  | "DESEMBOLSO_CONFIRMADO"
  | "DESEMBOLSO_FALLIDO"
  | "BECA_SUSPENDIDA"
  | "BECA_REACTIVADA"
  | "BECA_RENOVADA"
  | "BECA_FINALIZADA"
  | "COMPROMISO_BECARIO_RECHAZADO"
  | "RECORDATORIO_PLAZO_BECARIO";

export type CanalNotificacionCodigo = "CORREO_E_INTERNA";
export type PrioridadNotificacionCodigo = "NORMAL" | "ALTA";
export type EstadoEnvioNotificacionCodigo = "PENDIENTE" | "ENVIADA" | "FALLIDA";
export type TipoPlazoVencimientoCodigo =
  | "EVALUACION_COMITE"
  | "ENTREGA_REPORTE_ACADEMICO"
  | "SUBSANACION_DOCUMENTAL"
  | "ACEPTACION_OFERTA"
  | "SOLICITUD_RENOVACION"
  | "REVISION_SUSPENSION";
export type EntidadTipoNotificacion =
  | "CONVOCATORIA"
  | "BECA"
  | "REPORTE_ACADEMICO"
  | "EVALUACION_PERMANENCIA"
  | "POSTULACION"
  | "DOCUMENTO_POSTULACION"
  | "OFERTA_BECA"
  | "DESEMBOLSO"
  | "COMPROMISO_BECARIO";

export interface NotificacionDto {
  id: string;
  tipoHito: TipoHitoNotificacionCodigo;
  canal: CanalNotificacionCodigo;
  prioridad: PrioridadNotificacionCodigo;
  estadoEnvio: EstadoEnvioNotificacionCodigo;
  titulo: string;
  mensaje: string;
  accionEsperada: string | null;
  urlAccion: string | null;
  entidadTipo: EntidadTipoNotificacion | string;
  entidadId: string;
  leida: boolean;
  fechaEnvio: string | null;
  fechaLectura: string | null;
  fechaCreacion: string;
}

export interface ConfiguracionRecordatorioDto {
  programaBecaId: string;
  tipoPlazo: TipoPlazoVencimientoCodigo;
  diasAnticipacion: number[];
  activo: boolean;
  esPorDefecto: boolean;
  fechaUltimaModificacion: string | null;
}

export interface ConfigurarRecordatoriosComiteRequest {
  diasAnticipacion: number[];
  activo: boolean;
}
