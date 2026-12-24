export interface ProblemDetails {
  type?: string;
  title: string;
  status: number;
  detail?: string;
  instance?: string;
  codigo?: string;
  errors?: Record<string, string[]>;
}

const TITULOS_POR_ESTADO: Record<number, string> = {
  400: "Solicitud inválida",
  401: "No autenticado",
  403: "Permiso denegado",
  404: "Recurso no encontrado",
  409: "Conflicto de estado o unicidad",
  412: "Precondición fallida",
  422: "Regla de negocio no cumplida",
};

export class ApiProblemError extends Error {
  public readonly status: number;
  public readonly title: string;
  public readonly detail?: string;
  public readonly instance?: string;
  public readonly codigo?: string;
  public readonly type?: string;
  public readonly errors?: Record<string, string[]>;

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `Error HTTP ${problem.status}`);
    this.name = "ApiProblemError";
    this.status = problem.status;
    this.title = problem.title;
    this.detail = problem.detail;
    this.instance = problem.instance;
    this.codigo = problem.codigo;
    this.type = problem.type;
    this.errors = problem.errors;
  }

  get esErrorValidacion(): boolean {
    return this.status === 400;
  }

  get esNoAutenticado(): boolean {
    return this.status === 401;
  }

  get esPermisoDenegado(): boolean {
    return this.status === 403 && this.codigo === "PERMISO_DENEGADO";
  }

  get esNoEncontrado(): boolean {
    return this.status === 404;
  }

  get esConflicto(): boolean {
    return this.status === 409;
  }

  get esPrecondicionFallida(): boolean {
    return this.status === 412;
  }

  get esEntidadNoProcesable(): boolean {
    return this.status === 422;
  }
}

function esRecord(valor: unknown): valor is Record<string, unknown> {
  return typeof valor === "object" && valor !== null && !Array.isArray(valor);
}

function normalizarErroresCampo(valor: unknown): Record<string, string[]> | undefined {
  if (!esRecord(valor)) {
    return undefined;
  }

  const resultado: Record<string, string[]> = {};
  for (const [campo, mensajes] of Object.entries(valor)) {
    if (Array.isArray(mensajes)) {
      resultado[campo] = mensajes.filter((m): m is string => typeof m === "string");
    } else if (typeof mensajes === "string") {
      resultado[campo] = [mensajes];
    }
  }

  return Object.keys(resultado).length > 0 ? resultado : undefined;
}

/**
 * Convierte cualquier respuesta HTTP fallida en una instancia uniforme de `ApiProblemError`
 * sin lanzar excepciones de `JSON.parse` ante cuerpos vacíos o no JSON.
 */
export async function parsearProblemDetails(response: Response): Promise<ApiProblemError> {
  const status = response.status;
  const tituloPorDefecto = TITULOS_POR_ESTADO[status] ?? `Error HTTP ${status}`;
  let cuerpoTexto = "";

  try {
    cuerpoTexto = await response.text();
  } catch {
    return new ApiProblemError({
      status,
      title: tituloPorDefecto,
      detail: "No se pudo leer la respuesta de error del servidor.",
    });
  }

  if (cuerpoTexto.trim().length === 0) {
    return new ApiProblemError({
      status,
      title: tituloPorDefecto,
      detail: response.statusText || tituloPorDefecto,
    });
  }

  try {
    const json = JSON.parse(cuerpoTexto) as unknown;
    if (esRecord(json)) {
      const problem: ProblemDetails = {
        status: typeof json.status === "number" ? json.status : status,
        title: typeof json.title === "string" && json.title.trim() ? json.title : tituloPorDefecto,
        detail: typeof json.detail === "string" ? json.detail : undefined,
        instance: typeof json.instance === "string" ? json.instance : undefined,
        type: typeof json.type === "string" ? json.type : undefined,
        codigo:
          typeof json.codigo === "string"
            ? json.codigo
            : typeof json.code === "string"
              ? json.code
              : undefined,
        errors: normalizarErroresCampo(json.errors),
      };

      return new ApiProblemError(problem);
    }
  } catch {
    // Respuesta no JSON (ej. 502/503 de proxy o HTML de error)
  }

  return new ApiProblemError({
    status,
    title: tituloPorDefecto,
    detail: cuerpoTexto.slice(0, 300),
  });
}

export function crearErrorRed(mensaje?: string): ApiProblemError {
  return new ApiProblemError({
    status: 0,
    title: "Error de conexión",
    detail: mensaje ?? "No fue posible comunicarse con el servicio. Verifica tu conexión.",
    codigo: "ERROR_RED",
  });
}

const UUID_REGEX = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;

const TITULOS_LEGIBLES_POR_CODIGO: Record<string, string> = {
  FECHAS_CONVOCATORIA_INVALIDAS: "Cronología de fechas inválida",
  CUPOS_INSUFICIENTES: "Cupos insuficientes en el programa",
  CONVOCATORIA_SIN_DOCUMENTOS: "Faltan documentos requeridos",
  CONVOCATORIA_NO_EDITABLE: "Convocatoria no editable",
  CONVOCATORIA_FECHA_CIERRE_VENCIDA: "Fecha de cierre vencida",
  CONVOCATORIA_NO_ENCONTRADA: "Convocatoria no encontrada",
  CODIGO_CONVOCATORIA_DUPLICADO: "Código de convocatoria ya registrado",
  CRITERIOS_CONVOCATORIA_INVALIDOS: "Criterios de elegibilidad inválidos",
  CRITERIO_UNIVERSIDAD_INVALIDA: "Universidad no elegible",
  CRITERIO_CARRERA_INVALIDA: "Carrera no elegible",
  DOCUMENTO_REQUERIDO_DUPLICADO: "Documento requerido duplicado",
  DOCUMENTO_REQUERIDO_INVALIDO: "Datos del documento inválidos",
  DOCUMENTO_REQUERIDO_NO_ENCONTRADO: "Documento requerido no encontrado",
  PERIODO_ACADEMICO_NO_VIGENTE: "Periodo académico no disponible",
  PROGRAMA_NO_HABILITADO: "Programa no habilitado",
  PROGRAMA_BECA_NO_ENCONTRADO: "Programa de beca no encontrado",
  SERVICIO_PERIODO_ACADEMICO_NO_DISPONIBLE: "Calendario académico no disponible",
  CONFLICTO_CONCURRENCIA: "Conflicto de edición concurrente",
  CONCURRENCY_CONFLICT: "Conflicto de edición concurrente",
  SEGUNDO_FACTOR_REQUERIDO: "Verificación en dos pasos requerida",
  PERMISO_DENEGADO: "Sin permisos para esta acción",
  ROL_DECLARANTE_NO_AUTORIZADO: "Acción no autorizada para esta función",
  ROL_DECLARANTE_REQUERIDO: "Función declarante requerida",
  EVALUADOR_SIN_ASIGNACION_VIGENTE: "Sin asignación vigente sobre esta postulación",
  POSTULACION_SIN_CONTEXTO_EVALUACION: "Postulación sin proceso de evaluación",
  CONFLICTO_INTERES_YA_DECLARADO: "Conflicto de interés ya registrado",
  CONSOLIDACION_CERRADA: "Consolidación de ranking cerrada",
  VALIDACION_FALLIDA: "Revisa los datos ingresados",
  CONFLICTO_INTERES_NO_ENCONTRADO: "Conflicto de interés no encontrado",
  DELEGACION_YA_ASIGNADA: "Autoridad delegada ya asignada",
  CONFLICTO_NO_REQUIERE_DELEGACION: "Este conflicto no admite delegación",
  DELEGADO_INVALIDO: "Persona seleccionada no elegible",
  CONFLICTO_INTERES_DECISOR: "No puedes delegar sobre tu propio conflicto",
  POSTULANTE_NO_ENCONTRADO: "Perfil de postulante no registrado",
  POSTULANTE_DUPLICADO: "Postulante ya registrado",
  PERFIL_YA_REGISTRADO: "Postulante ya registrado",
  DOCUMENTO_IDENTIDAD_DUPLICADO: "Documento de identidad ya registrado",
  IDENTIDAD_DUPLICADA: "Documento de identidad ya registrado",
  PERFIL_POSTULANTE_INCOMPLETO: "Perfil de postulante incompleto",
  PERFIL_INCOMPLETO: "Perfil de postulante incompleto",
  DOBLE_BENEFICIO: "Incompatibilidad con beca activa",
  CONVOCATORIA_NO_ABIERTA: "Convocatoria no disponible para postulación",
  CONVOCATORIA_CERRADA: "Plazo de convocatoria cerrado",
  POSTULACION_DUPLICADA: "Ya tienes una postulación registrada",
  BORRADOR_NO_ENCONTRADO: "Borrador de postulación no encontrado",
  BORRADOR_NO_EDITABLE: "Este borrador ya no puede modificarse",
  DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS: "Faltan documentos obligatorios",
  DOCUMENTO_INVALIDO: "Archivo no válido",
  DOCUMENTO_SOPORTE_INVALIDO: "Archivo de soporte no válido",
  TIPO_ARCHIVO_NO_PERMITIDO: "Formato de archivo no permitido",
  ARCHIVO_DEMASIADO_GRANDE: "El archivo excede el tamaño máximo",
  SUBSANACION_NO_PERMITIDA: "Subsanación no disponible",
  PLAZO_SUBSANACION_VENCIDO: "Plazo de subsanación vencido",
  MOTIVO_RECHAZO_INVALIDO: "Motivo o fecha límite inválida",
  DOCUMENTO_NO_SUBSANABLE: "Acción no disponible para este documento",
  REAPERTURA_SUBSANACION_INVALIDA: "No es posible reabrir el plazo de subsanación",
  PROGRAMA_NO_AUTORIZADO: "Fuera de tu alcance de programa",
  PROGRAMA_NO_AUTORIZADO_ANULACION: "Fuera de tu alcance de programa",
  CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD: "Conflicto de interés declarado",
  COORDINADOR_CON_CONFLICTO_INTERES: "Conflicto de interés declarado",
  JUSTIFICACION_REQUERIDA: "Justificación obligatoria",
  POSTULACION_NO_EN_VERIFICACION: "Expediente fuera de etapa de verificación",
  TRANSICION_INVALIDA: "Operación no permitida en el estado actual",
  RETIRO_NO_PERMITIDO: "No es posible retirar esta postulación",
  ACCESO_RETIRO_POSTULACION_DENEGADO: "Sin permisos para retirar esta postulación",
  ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO: "Sin permisos para ver esta verificación",
  POSTULACION_NO_ENCONTRADA: "Postulación no encontrada",
  VERSION_CONFLICTO: "El estado de la postulación cambió",
  ROL_EN_USO: "Rol en uso por usuarios",
  ROL_SISTEMA_PROTEGIDO: "Rol de sistema protegido",
  ROL_DUPLICADO: "Rol duplicado",
  ROL_NO_ENCONTRADO: "Rol no encontrado",
  PERMISOS_INVALIDOS: "Permisos seleccionados no válidos",
  PERMISOS_REQUERIDOS: "Permisos obligatorios",
  ROLES_REQUERIDOS: "Roles obligatorios",
  ROL_INACTIVO: "Rol inactivo",
  ROL_NO_EXISTENTE: "Rol no disponible",
  USUARIO_DUPLICADO: "Usuario ya registrado",
  USUARIO_NO_ENCONTRADO: "Usuario no encontrado",
  AUTO_DESACTIVACION_NO_PERMITIDA: "Acción no permitida sobre tu propia cuenta",
  ULTIMO_DIRECCION_ACTIVO: "Última cuenta de Dirección activa",
  ALCANCE_PROGRAMA_REQUERIDO: "Alcance por programa obligatorio",
  TRANSICION_ESTADO_USUARIO_INVALIDA: "Cambio de estado no permitido",
  CODIGO_PERIODO_DUPLICADO: "Código de periodo ya registrado",
  ORDEN_SECUENCIA_PERIODO_DUPLICADO: "Orden de secuencia ya registrado",
  PERIODO_ACTUAL_DUPLICADO: "Ya existe un periodo vigente",
  PERIODO_ACADEMICO_NO_ENCONTRADO: "Periodo académico no encontrado",
  PERIODO_INMUTABLE: "Periodo no modificable",
  PERIODO_EN_USO: "Periodo en uso",
  RANGO_FECHAS_PERIODO_INVALIDO: "Rango de fechas inválido",
  MOTIVO_EXTENSION_PERIODO_REQUERIDO: "Motivo de extensión obligatorio",
  CONFIRMACION_ACTIVACION_PERIODO_REQUERIDA: "Confirmación explícita obligatoria",
  TRANSICION_PERIODO_INVALIDA: "Cambio de estado del periodo no permitido",
  CONSULTA_CERRADA: "Consulta cerrada",
  CONSULTA_NO_ENCONTRADA: "Consulta no encontrada",
  ACCESO_CONSULTA_DENEGADO: "Sin acceso a esta consulta",
  MENSAJE_CONSULTA_INVALIDO: "Revisa el mensaje ingresado",
  REFERENCIA_CONSULTA_NO_ENCONTRADA: "Expediente relacionado no encontrado",
  SERVICIO_REFERENCIAS_NO_DISPONIBLE: "No pudimos validar el expediente",
  DEPENDENCIA_NO_DISPONIBLE: "Servicio temporalmente no disponible",
  CONFLICTO_UNICIDAD: "Registro duplicado",
  NO_AUTENTICADO: "Sesión no autenticada",
};

const IDENTIFICADORES_TECNICOS_LEGIBLES: Record<string, string> = {
  ABIERTA: "Abierta",
  RESPONDIDA: "Respondida",
  POSTULACION: "Postulación",
  BECA: "Beca",
  NO_ELEGIBLE: "No elegible",
  DOCUMENTACION_NO_SUBSANADA: "documentación no subsanada",
  REGLA_ELEGIBILIDAD: "requisitos de elegibilidad no cumplidos",
  EN_VERIFICACION: "En verificación",
  EN_EVALUACION: "En evaluación",
  NO_SUBSANADO: "No subsanado",
  EN_REVISION: "En revisión",
  POSTULACION_ENVIADA: "Enviada",
  EN_LISTA_ESPERA: "En lista de espera",
  NO_OTORGADA: "No otorgada",
  OTORGADA: "Otorgada",
  RECHAZADA: "Rechazada",
  RETIRADA: "Retirada",
  RECIBIDA: "Recibida",
  APROBADO: "Aprobado",
  RECHAZADO: "Rechazado",
  CORREGIDO: "Corregido",
  CARGADO: "Cargado",
  BORRADOR: "Borrador",
  PUBLICADA: "Publicada",
  CERRADA: "Cerrada",
  CANCELADA: "Cancelada",
  EN_PROGRESO: "En progreso",
  DESCARTADO: "Descartado",
  PROGRAMADO: "Programado",
  VIGENTE: "Vigente",
  FINALIZADO: "Finalizado",
  ACTIVO: "Activo",
  INACTIVO: "Inactivo",
  PENDIENTE_ACTIVACION: "Pendiente de activación",
  ENLACE_INSTITUCIONAL: "Enlace universitario",
  INTERNO: "Interno",
};

const ENUM_TECNICO_REGEX = /\b[A-ZÁÉÍÓÚÑ]{2,}(?:_[A-Z0-9ÁÉÍÓÚÑ]+)*\b/g;

/**
 * Reemplaza títulos genéricos, cualquier UUID y enums técnicos SNAKE_CASE presentes en
 * mensajes de error del servidor por títulos específicos y nombres legibles para el usuario.
 */
export function humanizarErrorServidor(
  error: unknown,
  mapaNombres: ReadonlyMap<string, string>,
): unknown {
  if (!error) {
    return error;
  }

  const mapaMinusculas = new Map<string, string>();
  mapaNombres.forEach((nombre, id) => {
    mapaMinusculas.set(id.trim().toLowerCase(), nombre);
  });

  const reemplazarUuids = (texto: string): string =>
    texto.replace(UUID_REGEX, (match) => mapaMinusculas.get(match.toLowerCase()) ?? "el registro seleccionado");

  const humanizarTexto = (texto: string): string =>
    reemplazarUuids(texto)
      .replace(/\[Idempotency-Key:[^\]]*\]/gi, "")
      .replace(/\(?\bRN-(?:PLT|POS|PRG|BEC|AUD)-\d+\)?/gi, "")
      .replace(/\b(?:en|por|desde|de)\s+MS-(?:PRG|POS|BEC|PLT|AUD)\b/gi, "")
      .replace(/\bMS-(?:PRG|POS|BEC|PLT|AUD)\b/gi, "el servicio correspondiente")
      .replace(/\b(?:en|de)\s+Keycloak\b/gi, "")
      .replace(/\bKeycloak\b/gi, "el sistema de autenticación")
      .replace(/\bTOTP\b/gi, "verificación en dos pasos")
      .replace(/\bSignalR\b/gi, "mensajería en tiempo real")
      .replace(/\bWebSockets?\b/gi, "conexión en tiempo real")
      .replace(/\bHubException\b/gi, "")
      .replace(ENUM_TECNICO_REGEX, (token) => {
        const traduccion = IDENTIFICADORES_TECNICOS_LEGIBLES[token];
        if (traduccion) {
          return traduccion;
        }
        if (token.includes("_")) {
          return token.toLowerCase().replace(/_/g, " ");
        }
        return token;
      })
      .replace(/\s{2,}/g, " ")
      .replace(/\s+([.,;:])/g, "$1")
      .trim();

  if (error instanceof ApiProblemError) {
    const errorsHumanizados = error.errors
      ? Object.fromEntries(
          Object.entries(error.errors).map(([campo, mensajes]) => [
            campo,
            mensajes.map(humanizarTexto),
          ]),
        )
      : undefined;

    const codigoNormalizado = error.codigo?.trim().toUpperCase();
    const tituloNormalizado = error.title.trim().toLowerCase();
    const tituloHumanizado =
      (codigoNormalizado && TITULOS_LEGIBLES_POR_CODIGO[codigoNormalizado]) ||
      (tituloNormalizado === "error de regla de negocio" ||
      tituloNormalizado === "regla de negocio no cumplida"
        ? error.status >= 500
          ? "Servicio temporalmente no disponible"
          : "Revisa los datos ingresados"
        : error.status >= 500 && !error.title.trim()
          ? "Servicio temporalmente no disponible"
          : humanizarTexto(error.title));

    return new ApiProblemError({
      status: error.status,
      title: tituloHumanizado,
      detail: error.detail ? humanizarTexto(error.detail) : undefined,
      instance: error.instance,
      codigo: error.codigo,
      type: error.type,
      errors: errorsHumanizados,
    });
  }

  if (error instanceof Error) {
    return new Error(humanizarTexto(error.message));
  }

  return error;
}
