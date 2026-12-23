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
  POSTULANTE_NO_ENCONTRADO: "Perfil de postulante no registrado",
  POSTULANTE_DUPLICADO: "Postulante ya registrado",
  DOCUMENTO_IDENTIDAD_DUPLICADO: "Documento de identidad ya registrado",
  PERFIL_POSTULANTE_INCOMPLETO: "Perfil de postulante incompleto",
  CONVOCATORIA_NO_ABIERTA: "Convocatoria no disponible para postulación",
  CONVOCATORIA_CERRADA: "Plazo de convocatoria cerrado",
  POSTULACION_DUPLICADA: "Ya tienes una postulación registrada",
  BORRADOR_NO_ENCONTRADO: "Borrador de postulación no encontrado",
  BORRADOR_NO_EDITABLE: "Este borrador ya no puede modificarse",
  DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS: "Faltan documentos obligatorios",
  DOCUMENTO_INVALIDO: "Archivo no válido",
  TIPO_ARCHIVO_NO_PERMITIDO: "Formato de archivo no permitido",
  ARCHIVO_DEMASIADO_GRANDE: "El archivo excede el tamaño máximo",
  SUBSANACION_NO_PERMITIDA: "Subsanación no disponible",
  PLAZO_SUBSANACION_VENCIDO: "Plazo de subsanación vencido",
  RETIRO_NO_PERMITIDO: "No es posible retirar esta postulación",
  POSTULACION_NO_ENCONTRADA: "Postulación no encontrada",
  VERSION_CONFLICTO: "El estado de la postulación cambió",
};

/**
 * Reemplaza títulos genéricos y cualquier UUID presente en mensajes de error del servidor
 * por títulos específicos y nombres legibles usando el mapa de catálogos cargados en la vista.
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

  if (error instanceof ApiProblemError) {
    const errorsHumanizados = error.errors
      ? Object.fromEntries(
          Object.entries(error.errors).map(([campo, mensajes]) => [
            campo,
            mensajes.map(reemplazarUuids),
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
          : reemplazarUuids(error.title));

    return new ApiProblemError({
      status: error.status,
      title: tituloHumanizado,
      detail: error.detail ? reemplazarUuids(error.detail) : undefined,
      instance: error.instance,
      codigo: error.codigo,
      type: error.type,
      errors: errorsHumanizados,
    });
  }

  if (error instanceof Error) {
    return new Error(reemplazarUuids(error.message));
  }

  return error;
}
