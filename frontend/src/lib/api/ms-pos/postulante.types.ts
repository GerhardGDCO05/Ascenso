export type CondicionAcademicaCodigo = "ADMITIDO" | "MATRICULADO";

export type EstadoCivilCodigo = "SOLTERO" | "CASADO" | "DIVORCIADO" | "VIUDO";

export type OcupacionCodigo =
  | "EMPLEADO"
  | "INDEPENDIENTE"
  | "ESTUDIANTE"
  | "LABORES_HOGAR"
  | "JUBILADO"
  | "NO_TRABAJA"
  | "OTRO";

export type ParentescoCodigo =
  | "PADRE"
  | "MADRE"
  | "HERMANO"
  | "HIJO"
  | "PAREJA"
  | "OTRO";

export type EstadoPerfilCodigo = "INCOMPLETO" | "COMPLETO";

export type EstadoBorradorCodigo = "EN_PROGRESO" | "ENVIADO" | "DESCARTADO";

export type EstadoPostulacionCodigo =
  | "RECIBIDA"
  | "EN_VERIFICACION"
  | "EN_EVALUACION"
  | "NO_ELEGIBLE"
  | "OTORGADA"
  | "RECHAZADA"
  | "RETIRADA";

export type EstadoDocumentoPostulacionCodigo =
  | "CARGADO"
  | "EN_REVISION"
  | "APROBADO"
  | "RECHAZADO"
  | "CORREGIDO"
  | "NO_SUBSANADO";

export interface DatosContactoDto {
  correoElectronico: string;
  telefono: string;
}

export interface MiembroFamiliarDto {
  id: string;
  parentesco: string;
  edad: number;
  ocupacion: string;
  ingresoMensual: number;
}

export interface PostulanteDto {
  id: string;
  personaId: string | null;
  usuarioId: string;
  numeroDocumentoIdentidad: string;
  nombres: string;
  apellidos: string;
  nombreCompleto: string;
  datosContacto: DatosContactoDto;
  universidadAliadaId: string;
  carreraId: string;
  periodoAcademicoId: string;
  condicionAcademica: CondicionAcademicaCodigo;
  estadoCivil: EstadoCivilCodigo | null;
  promedioActual: number | null;
  trabaja: boolean | null;
  ocupacion: string | null;
  ingresoMensualPostulante: number | null;
  numeroIntegrantesFamilia: number | null;
  ingresoFamiliarMensualTotal: number | null;
  miembrosFamiliares: MiembroFamiliarDto[];
  estadoPerfil: EstadoPerfilCodigo;
  aceptaTratamientoDatos: boolean;
  fechaRegistro: string;
  fechaNacimiento?: string | null;
  version?: number;
}

export interface RegistrarPostulanteRequest {
  numeroDocumentoIdentidad: string;
  nombres: string;
  apellidos: string;
  datosContacto: DatosContactoDto;
  universidadAliadaId: string;
  carreraId: string;
  periodoAcademicoId: string;
  condicionAcademica: CondicionAcademicaCodigo;
  aceptaTratamientoDatos: boolean;
  fechaNacimiento?: string | null;
}

export interface DatosMiembroFamiliarRequest {
  parentesco: string;
  edad: number | null;
  ocupacion: string;
  ingresoMensual: number | null;
}

export interface ActualizarPerfilSocioeconomicoRequest {
  estadoCivil: EstadoCivilCodigo;
  promedioActual: number | null;
  trabaja: boolean | null;
  ocupacion: string;
  ingresoMensualPostulante: number | null;
  miembrosFamiliares: DatosMiembroFamiliarRequest[] | null;
  versionEsperada?: number | null;
}

export interface CriteriosElegibilidadConvocatoriaDto {
  promedioMinimo: number;
  edadMinima: number;
  edadMaxima: number;
  topeIngresoFamiliar: number;
  universidadesPermitidasIds: string[];
  carrerasPermitidasIds: string[];
}

export interface DocumentoRequeridoConvocatoriaDto {
  id: string;
  tipoDocumento: string;
  nombre: string;
  descripcion: string | null;
  obligatorio: boolean;
  tiposMimePermitidos: string[];
  tamanioMaximoMb: number;
}

export interface ConvocatoriaAbiertaDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  periodoAcademicoId: string;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacionDocumentos: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  requiereRevisionDocumentalPrevia: boolean;
  cuposAsignados: number;
  criteriosElegibilidad: CriteriosElegibilidadConvocatoriaDto;
  documentosRequeridos: DocumentoRequeridoConvocatoriaDto[];
}

export interface ConvocatoriaPublicaDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  periodoAcademicoId: string;
  estado: string;
  abiertaParaPostulacion: boolean;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacionDocumentos: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  requiereRevisionDocumentalPrevia: boolean;
  cuposAsignados: number;
  criteriosElegibilidad: CriteriosElegibilidadConvocatoriaDto;
  documentosRequeridos: DocumentoRequeridoConvocatoriaDto[];
  fechaPublicacion: string | null;
}

export interface BorradorPostulacionResumenDto {
  id: string;
  postulanteId: string;
  convocatoriaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: EstadoBorradorCodigo;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  version?: number;
}

export interface DocumentoSoporteBorradorDto {
  id: string;
  documentoRequeridoId: string;
  nombreArchivoOriginal: string;
  tipoMime: string;
  tamanioBytes: number;
  hashSha256: string;
  fechaCarga: string;
}

export interface UrlPrevisualizacionDocumentoDto {
  url: string;
  expiraEn: string;
}

export interface BorradorPostulacionDto {
  id: string;
  postulanteId: string;
  convocatoriaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: EstadoBorradorCodigo;
  fechaCreacion: string;
  fechaUltimaModificacion: string;
  documentosRequeridos: DocumentoRequeridoConvocatoriaDto[];
  documentosCargados: DocumentoSoporteBorradorDto[];
  obligatoriosCargados: number;
  totalObligatorios: number;
  version?: number;
}

export interface HistorialDocumentoPostulacionDto {
  id: string;
  numeroVersion: number;
  nombreArchivoOriginal: string;
  tipoMime: string;
  tamanioBytes: number;
  hashSha256: string;
  estado: EstadoDocumentoPostulacionCodigo;
  observacion: string | null;
  usuarioActorId: string;
  fechaRegistro: string;
}

export interface DocumentoPostulacionDto {
  id: string;
  documentoRequeridoId: string;
  nombreArchivoOriginal: string;
  tipoMime: string;
  tamanioBytes: number;
  hashSha256: string;
  fechaCarga: string;
  congelado: boolean;
  estado: EstadoDocumentoPostulacionCodigo;
  versionActual: number;
  motivoRechazo: string | null;
  fechaLimiteCorreccion: string | null;
  puedeSubsanar: boolean;
  historial: HistorialDocumentoPostulacionDto[];
}

export interface PostulacionResumenDto {
  id: string;
  codigoPostulacion: string;
  borradorPostulacionId: string;
  postulanteId: string;
  convocatoriaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: EstadoPostulacionCodigo;
  fechaEnvio: string;
  cantidadDocumentosCongelados: number;
  version: number;
}

export interface DetalleReglaEvaluadaDto {
  codigo: string;
  cumple: boolean;
  esExcluyente: boolean;
  valorEsperado: string;
  valorObtenido: string;
  mensaje: string;
}

export interface HistorialEstadoPostulacionDto {
  id: string;
  estadoAnterior: string;
  estadoNuevo: string;
  motivo: string;
  usuarioActorId: string;
  fechaCambio: string;
}

export interface VerificacionElegibilidadDto {
  id: string;
  postulacionId: string;
  fechaVerificacion: string;
  resultado: string;
  esElegible: boolean;
  motivoNoElegibilidad: string | null;
  anuladaPorCoordinador: boolean;
  coordinadorAnuladorId: string | null;
  justificacionAnulacion: string | null;
  fechaAnulacion: string | null;
  reglasEvaluadas: DetalleReglaEvaluadaDto[];
  estadoPostulacion: EstadoPostulacionCodigo;
  causaNoElegibilidad: string | null;
  reglasIncumplidas: DetalleReglaEvaluadaDto[];
  mensajeEstadoPostulante: string;
  puedeConsultarFundacion: boolean;
  urlCanalConsultas: string | null;
  puedeAnularElegibilidad?: boolean;
}

export interface PostulacionDto {
  id: string;
  codigoPostulacion: string;
  borradorPostulacionId: string;
  postulanteId: string;
  convocatoriaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: EstadoPostulacionCodigo;
  estadoElegibilidadAutomatica: string;
  causaNoElegibilidad: string | null;
  justificacionUltimaReapertura: string | null;
  fechaUltimaReapertura: string | null;
  fechaEnvio: string;
  documentos: DocumentoPostulacionDto[];
  verificacionElegibilidad?: VerificacionElegibilidadDto | null;
  historialEstados?: HistorialEstadoPostulacionDto[] | null;
  puedeRetirar?: boolean;
  version?: number;
  postulante?: DatosClavePostulanteResumenDto | null;
}

export interface DatosClavePostulanteResumenDto {
  postulanteId: string;
  documentoIdentidad: string;
  nombres: string;
  apellidos: string;
  correoElectronico: string;
  estadoPerfil: EstadoPerfilCodigo;
}

export interface DocumentoFaltanteObligatorioDto {
  documentoRequeridoId: string;
  tipoDocumento: string;
  nombre: string;
}

export interface ResumenPrevioEnvioBorradorDto {
  borradorId: string;
  convocatoriaId: string;
  codigoConvocatoria: string;
  nombreConvocatoria: string;
  fechaCierreConvocatoria: string;
  estadoBorrador: EstadoBorradorCodigo;
  postulante: DatosClavePostulanteResumenDto;
  documentosRequeridos: DocumentoRequeridoConvocatoriaDto[];
  documentosCargados: DocumentoSoporteBorradorDto[];
  documentosObligatoriosFaltantes: DocumentoFaltanteObligatorioDto[];
  obligatoriosCargados: number;
  totalObligatorios: number;
  puedeEnviar: boolean;
}

export interface RetirarPostulacionRequest {
  versionEsperada?: number | null;
  motivo?: string | null;
}
