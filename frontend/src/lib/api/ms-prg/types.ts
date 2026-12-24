export interface PaginadoResponse<T> {
  items: T[];
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
}

// ============================================================================
// FR-13 — Donantes y Aportes
// ============================================================================

export type TipoDonante = "EMPRESA" | "ORGANIZACION" | "EGRESADO_PERSONA";
export type EstadoDonante = "ACTIVO" | "INACTIVO";
export type EstadoAporte = "PENDIENTE_VERIFICACION" | "CONFIRMADO" | "ANULADO";

export interface ContactoDonanteDto {
  nombreRepresentante: string;
  cargo: string;
  emailContacto: string;
  telefonoContacto: string;
}

export interface DonanteResumenDto {
  id: string;
  tipoDonante: TipoDonante | string;
  razonSocialNombre: string;
  identificacionFiscal: string;
  email: string;
  estadoDonante: EstadoDonante | string;
  moneda: string;
  saldoTotalHistorico: number;
  saldoDisponibleAsignacion: number;
  fechaCreacion: string;
  version: number;
}

export interface DonanteDetalleDto {
  id: string;
  tipoDonante: TipoDonante | string;
  razonSocialNombre: string;
  identificacionFiscal: string;
  email: string;
  telefono: string;
  direccionFiscal: string;
  contactoPrincipal: ContactoDonanteDto;
  estadoDonante: EstadoDonante | string;
  moneda: string;
  saldoTotalHistorico: number;
  saldoDisponibleAsignacion: number;
  fechaCreacion: string;
  usuarioCreacionId: string;
  fechaUltimaModificacion: string;
  usuarioModificacionId: string;
  version: number;
}

export interface AporteDonanteDto {
  id: string;
  donanteId: string;
  montoAporte: number;
  moneda: string;
  periodoAcademicoId: string;
  fechaAporte: string;
  bancoEmisor: string;
  numeroReferenciaBancaria: string;
  urlComprobanteFirebase: string;
  estadoAporte: EstadoAporte | string;
  observaciones?: string | null;
  fechaCreacion: string;
  registradoPorUsuarioId: string;
}

export interface RegistrarDonanteRequest {
  tipoDonante: TipoDonante;
  razonSocialNombre: string;
  identificacionFiscal: string;
  email: string;
  telefono: string;
  direccionFiscal: string;
  contactoPrincipal: ContactoDonanteDto;
  usuarioCreacionId?: string | null;
}

export interface ActualizarContactoDonanteRequest {
  email: string;
  telefono: string;
  direccionFiscal: string;
  contactoPrincipal: ContactoDonanteDto;
  usuarioModificacionId?: string | null;
}

export interface RegistrarAporteDonanteRequest {
  montoAporte: number;
  moneda: string;
  periodoAcademicoId: string;
  fechaAporte: string;
  bancoEmisor: string;
  numeroReferenciaBancaria: string;
  urlComprobanteFirebase: string;
  observaciones?: string | null;
  registradoPorUsuarioId?: string | null;
}

export interface ConsultarDonantesParams {
  pagina?: number;
  tamanoPagina?: number;
  tipoDonante?: string;
  estadoDonante?: string;
  busqueda?: string;
}

// ============================================================================
// FR-14 — Universidades Aliadas y Convenios
// ============================================================================

export type EstadoUniversidad = "ACTIVA" | "INACTIVA";
export type EstadoConvenio = "VIGENTE" | "VENCIDO" | "SUSPENDIDO";
export type EstadoVersionCosto = "VIGENTE" | "HISTORICO";

export interface ContactoEnlaceDto {
  nombre: string;
  email: string;
  telefono: string;
}

export interface CuentaBancariaInstitucionalDto {
  banco: string;
  tipoCuenta: string;
  numeroCuentaCifrado: string;
  rifTitular: string;
}

export interface ConvenioDto {
  id: string;
  universidadAliadaId: string;
  numeroConvenio: string;
  terminosResumen: string;
  fechaInicio: string;
  fechaFin: string;
  urlDocumentoPdfFirebase: string;
  permiteIntercambioAutomaticoDatos: boolean;
  estado: EstadoConvenio | string;
  fechaCreacion: string;
}

export interface CarreraElegibleDto {
  id: string;
  universidadAliadaId: string;
  codigoCarrera: string;
  nombre: string;
  duracionSemestres: number;
  activa: boolean;
}

export interface CostoMatriculaReferenciaDto {
  id: string;
  carreraElegibleId: string;
  periodoAcademicoId: string;
  numeroVersion: number;
  montoReferenciaMatricula: number;
  moneda: string;
  fechaVigenciaDesde: string;
  fechaVigenciaHasta?: string | null;
  estado: EstadoVersionCosto | string;
}

export interface UniversidadResumenDto {
  id: string;
  codigoInstitucional: string;
  nombre: string;
  estado: EstadoUniversidad | string;
  tieneConvenioVigente: boolean;
  totalCarreras: number;
  version: number;
}

export interface UniversidadDetalleDto {
  id: string;
  codigoInstitucional: string;
  nombre: string;
  direccion: string;
  contactoEnlace: ContactoEnlaceDto;
  cuentaBancariaInstitucional?: CuentaBancariaInstitucionalDto | null;
  usuarioEnlaceId?: string | null;
  estado: EstadoUniversidad | string;
  tieneConvenioVigente: boolean;
  version: number;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  convenios: ConvenioDto[];
  carreras: CarreraElegibleDto[];
}

export interface RegistrarUniversidadConvenioRequest {
  codigoInstitucional: string;
  nombre: string;
  direccion: string;
  contactoEnlace: ContactoEnlaceDto;
  cuentaBancariaInstitucional?: CuentaBancariaInstitucionalDto | null;
  usuarioEnlaceId?: string | null;
  numeroConvenio: string;
  terminosResumen: string;
  fechaInicioConvenio: string;
  fechaFinConvenio: string;
  urlDocumentoPdfFirebase: string;
  permiteIntercambioAutomaticoDatos?: boolean;
  usuarioCreacionId?: string | null;
}

export interface RegistrarNuevoConvenioRequest {
  numeroConvenio: string;
  terminosResumen: string;
  fechaInicio: string;
  fechaFin: string;
  urlDocumentoPdfFirebase: string;
  permiteIntercambioAutomaticoDatos?: boolean;
  usuarioModificacionId?: string | null;
}

export interface AgregarCarreraElegibleRequest {
  codigoCarrera: string;
  nombre: string;
  duracionSemestres: number;
  usuarioModificacionId?: string | null;
}

export interface ActualizarCostoMatriculaRequest {
  periodoAcademicoId: string;
  montoReferenciaMatricula: number;
  moneda: string;
  usuarioModificacionId?: string | null;
}

export interface ConsultarUniversidadesParams {
  pagina?: number;
  tamanoPagina?: number;
  estado?: string;
  busqueda?: string;
}

// ============================================================================
// FR-11 y FR-12 — Programas de Becas y Control Presupuestario
// ============================================================================

export type EstadoProgramaBeca =
  | "BORRADOR"
  | "CONFIGURADO"
  | "ACTIVO"
  | "CERRADO"
  | "ARCHIVADO";

export type ModalidadCobertura = "TOTAL" | "PARCIAL" | "MONTO_FIJO";
export type FrecuenciaReporteAcademico = "SEMESTRAL" | "TRIMESTRAL" | "ANUAL";
export type ConsecuenciaIncumplimiento = "LLAMADO_ATENCION" | "SUSPENSION" | "REVOCACION";
export type EstadoAsignacionFondo = "ASIGNADA" | "DESASIGNADA";

export const TIPOS_MOVIMIENTO_PRESUPUESTARIO = [
  "ASIGNACION_DONANTE",
  "REAJUSTE_DONANTE",
  "RESERVA_CUPO",
  "CONFIRMACION_RESERVA",
  "ACTIVACION_BECA",
  "CONFIRMACION_DESEMBOLSO",
  "LIBERACION_RESERVA",
  "CIERRE_PERIODO",
] as const;

export type TipoMovimientoPresupuestario = (typeof TIPOS_MOVIMIENTO_PRESUPUESTARIO)[number];

export interface PoliticaCoberturaDto {
  modalidad: ModalidadCobertura | string;
  porcentajeCobertura: number;
  montoFijoPeriodo: number;
  moneda: string;
}

export interface CriteriosElegibilidadProgramaDto {
  promedioMinimoIngreso: number;
  edadMinima: number;
  edadMaxima: number;
  topeIngresoFamiliarMensual: number;
  universidadesElegiblesIds: string[];
  carrerasElegiblesIds: string[];
}

export interface CondicionesPermanenciaDto {
  promedioMinimoRenovacion: number;
  materiasMinimasAprobadas: number;
  maximoMateriasReprobadas: number;
  horasServicioPorPeriodo: number;
  frecuenciaReportes: FrecuenciaReporteAcademico | string;
  consecuenciaIncumplimiento: ConsecuenciaIncumplimiento | string;
  margenRiesgoPromedio: number;
  duracionMaximaPausaPeriodos: number;
  permiteRenovacionTardiaExcepcional: boolean;
}

export interface AsignacionFondoProgramaDto {
  id: string;
  donanteId: string;
  periodoAcademicoId: string;
  montoAsignado: number;
  estado: EstadoAsignacionFondo | string;
  fechaAsignacion: string;
  autorizadoPorUsuarioId: string;
}

export interface ProgramaBecaResumenDto {
  id: string;
  codigo: string;
  nombre: string;
  modalidadCobertura: ModalidadCobertura | string;
  cupoTotal: number;
  cuposOcupados: number;
  periodoInicialId: string;
  presupuestoTotalAsignado: number;
  moneda: string;
  estado: EstadoProgramaBeca | string;
  vigenciaDesde: string;
  vigenciaHasta: string;
}

export interface ProgramaBecaDetalleDto {
  id: string;
  codigo: string;
  nombre: string;
  descripcion: string;
  politicaCobertura: PoliticaCoberturaDto;
  cupoTotal: number;
  cuposOcupados: number;
  duracionPeriodos: number;
  periodoInicialId: string;
  vigenciaDesde: string;
  vigenciaHasta: string;
  permiteAcumulacion: boolean;
  requiereCompromisoFirmado: boolean;
  terminosCompromisoEspecial?: string | null;
  presupuestoTotalAsignado: number;
  moneda: string;
  estado: EstadoProgramaBeca | string;
  criteriosElegibilidad?: CriteriosElegibilidadProgramaDto | null;
  condicionesPermanencia?: CondicionesPermanenciaDto | null;
  asignacionesFondo: AsignacionFondoProgramaDto[];
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  version?: number;
}

export interface BalancePresupuestarioProgramaResponse {
  programaBecaId: string;
  codigo: string;
  nombre: string;
  estado: EstadoProgramaBeca | string;
  moneda: string;
  presupuestoTotalAsignado: number;
  presupuestoReservado: number;
  presupuestoEjecutado: number;
  presupuestoDisponible: number;
  cupoTotal: number;
  cuposReservados: number;
  cuposOcupados: number;
  cuposDisponibles: number;
  fechaUltimaModificacion: string;
}

export interface MovimientoPresupuestarioResponse {
  id: string;
  programaBecaId: string;
  tipoMovimiento: TipoMovimientoPresupuestario | string;
  monto: number;
  moneda: string;
  referenciaExternaId?: string | null;
  periodoAcademicoId: string;
  descripcion: string;
  fechaMovimiento: string;
  usuarioAutorId: string;
}

export interface CierrePeriodoProgramaResponse {
  programaBecaId: string;
  periodoAcademicoId: string;
  estadoProgramaResultante: EstadoProgramaBeca | string;
  saldoNoEjecutadoConsolidado: number;
  presupuestoEjecutadoTotal: number;
  movimientoCierre: MovimientoPresupuestarioResponse;
  balanceResultante: BalancePresupuestarioProgramaResponse;
}

export interface CrearProgramaBecaRequest {
  codigo: string;
  nombre: string;
  descripcion: string;
  politicaCobertura: PoliticaCoberturaDto;
  cupoTotal: number;
  duracionPeriodos: number;
  periodoInicialId: string;
  vigenciaDesde: string;
  vigenciaHasta: string;
  permiteAcumulacion: boolean;
  requiereCompromisoFirmado: boolean;
  terminosCompromisoEspecial?: string | null;
  usuarioCreacionId?: string | null;
}

export interface ItemAsignacionDonanteCommand {
  donanteId: string;
  periodoAcademicoId: string;
  montoAsignado: number;
}

export interface AsignarPresupuestoDonantesRequest {
  asignaciones: ItemAsignacionDonanteCommand[];
  autorizadoPorUsuarioId?: string | null;
}

export interface ReajustarPresupuestoDonanteRequest {
  montoAReducir: number;
  usuarioModificacionId?: string | null;
}

export interface ConfigurarCriteriosElegibilidadRequest {
  criteriosElegibilidad: CriteriosElegibilidadProgramaDto;
  condicionesPermanencia: CondicionesPermanenciaDto;
  usuarioModificacionId?: string | null;
}

export interface CerrarPeriodoProgramaRequest {
  periodoAcademicoId: string;
  observaciones: string;
  cerrarProgramaDefinitivamente?: boolean;
  usuarioModificacionId?: string | null;
}

export interface ConsultarProgramasParams {
  pagina?: number;
  tamanoPagina?: number;
  estado?: string;
  periodoInicialId?: string;
  modalidadCobertura?: string;
  busqueda?: string;
}

export interface ConsultarMovimientosParams {
  pagina?: number;
  tamanoPagina?: number;
  tipoMovimiento?: string;
  periodoAcademicoId?: string;
  referenciaExternaId?: string;
}

// ============================================================================
// RF-02.1 y RF-03.1 — Convocatorias y Documentos Requeridos
// ============================================================================

export type EstadoConvocatoriaCodigo = "BORRADOR" | "PUBLICADA" | "CERRADA" | "CANCELADA";

export interface CriteriosElegibilidadCicloDto {
  promedioMinimo: number;
  edadMinima: number;
  edadMaxima: number;
  topeIngresoFamiliar: number;
  universidadesPermitidasIds: string[];
  carrerasPermitidasIds: string[];
}

export interface DocumentoRequeridoDto {
  id: string;
  tipoDocumento: string;
  nombre: string;
  descripcion: string | null;
  obligatorio: boolean;
  tiposMimePermitidos: string[];
  tamanioMaximoMb: number;
}

export interface ConvocatoriaResumenDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  periodoAcademicoId: string;
  estado: EstadoConvocatoriaCodigo | string;
  fechaApertura: string;
  fechaCierre: string;
  cuposAsignados: number;
  fechaPublicacion: string | null;
  version?: number;
}

export interface ConvocatoriaDetalleDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  periodoAcademicoId: string;
  estado: EstadoConvocatoriaCodigo | string;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacionDocumentos: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  requiereRevisionDocumentalPrevia: boolean;
  cuposAsignados: number;
  criteriosElegibilidad: CriteriosElegibilidadCicloDto;
  documentosRequeridos: DocumentoRequeridoDto[];
  fechaPublicacion: string | null;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  version?: number;
}

export interface ConsultarConvocatoriasParams {
  pagina?: number;
  tamanoPagina?: number;
  estado?: EstadoConvocatoriaCodigo | "";
  programaBecaId?: string;
  busqueda?: string;
}

export interface CrearConvocatoriaRequest {
  programaBecaId: string;
  periodoAcademicoId: string;
  codigo: string;
  nombre: string;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacionDocumentos: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  requiereRevisionDocumentalPrevia: boolean;
  cuposAsignados: number;
  criteriosElegibilidad: CriteriosElegibilidadCicloDto;
  usuarioCreacionId?: string | null;
}

export interface EditarConvocatoriaRequest {
  periodoAcademicoId: string;
  nombre: string;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacionDocumentos: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  requiereRevisionDocumentalPrevia: boolean;
  cuposAsignados: number;
  criteriosElegibilidad: CriteriosElegibilidadCicloDto;
  usuarioModificacionId?: string | null;
  versionEsperada?: number | null;
}

export interface PublicarConvocatoriaRequest {
  usuarioModificacionId?: string | null;
  versionEsperada?: number | null;
}

export interface GuardarDocumentoRequeridoRequest {
  tipoDocumento: string;
  nombre: string;
  descripcion?: string | null;
  obligatorio: boolean;
  tiposMimePermitidos: string[];
  tamanioMaximoMb: number;
  usuarioModificacionId?: string | null;
  versionEsperada?: number | null;
}
