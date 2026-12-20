export type PerfilCargaDocumento = "comprobante-aporte" | "convenio-universidad";

export interface OpcionesCargaDocumento {
  perfil: PerfilCargaDocumento;
  /** Identificador de donante (RF-13) o universidad (RF-14) */
  entidadId: string;
  /** Permite sobrescribir el tamaño máximo en bytes para pruebas o reglas específicas */
  maxBytes?: number;
}

export interface ResultadoCargaDocumento {
  uri: string;
  ruta: string;
  nombreOriginal: string;
  tipoMime: string;
  tamanoBytes: number;
}

export interface StorageAdapter {
  subirDocumento(archivo: File, opciones: OpcionesCargaDocumento): Promise<ResultadoCargaDocumento>;
}

export class StorageValidationError extends Error {
  public readonly codigo: "ARCHIVO_VACIO" | "MIME_NO_PERMITIDO" | "TAMANO_EXCEDIDO" | "ENTIDAD_REQUERIDA";

  constructor(
    codigo: StorageValidationError["codigo"],
    mensaje: string,
  ) {
    super(mensaje);
    this.name = "StorageValidationError";
    this.codigo = codigo;
  }
}

export class StorageConfigError extends Error {
  public readonly variablesFaltantes: string[];

  constructor(variablesFaltantes: string[]) {
    super(
      `Configuración incompleta de Firebase Storage. Faltan las variables: ${variablesFaltantes.join(", ")}.`,
    );
    this.name = "StorageConfigError";
    this.variablesFaltantes = variablesFaltantes;
  }
}
