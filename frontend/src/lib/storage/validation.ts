import { type PerfilCargaDocumento, StorageValidationError } from "@/lib/storage/types";

export const TAMANO_MAXIMO_DEFECTO_BYTES = 10 * 1024 * 1024; // 10 MB

export const TIPOS_MIME_POR_PERFIL: Record<PerfilCargaDocumento, readonly string[]> = {
  "comprobante-aporte": ["application/pdf", "image/png", "image/jpeg", "image/webp"],
  "convenio-universidad": ["application/pdf"],
};

const EXTENSION_POR_MIME: Record<string, string> = {
  "application/pdf": "pdf",
  "image/png": "png",
  "image/jpeg": "jpg",
  "image/webp": "webp",
};

export function obtenerTamanoMaximoBytes(maxBytesOpcional?: number): number {
  if (typeof maxBytesOpcional === "number" && maxBytesOpcional > 0) {
    return maxBytesOpcional;
  }

  const rawEnv = process.env.NEXT_PUBLIC_STORAGE_MAX_BYTES;
  const parsed = rawEnv ? Number.parseInt(rawEnv, 10) : Number.NaN;
  return Number.isFinite(parsed) && parsed > 0 ? parsed : TAMANO_MAXIMO_DEFECTO_BYTES;
}

export function obtenerExtensionDesdeMime(tipoMime: string): string {
  return EXTENSION_POR_MIME[tipoMime] ?? "bin";
}

/**
 * Valida un archivo antes de iniciar cualquier transferencia hacia Firebase Storage.
 */
export function validarArchivoParaCarga(
  archivo: File,
  perfil: PerfilCargaDocumento,
  entidadId: string,
  maxBytesOpcional?: number,
): void {
  if (!entidadId || entidadId.trim().length === 0) {
    throw new StorageValidationError(
      "ENTIDAD_REQUERIDA",
      "Debes especificar el identificador de la entidad antes de subir el documento.",
    );
  }

  if (archivo.size <= 0) {
    throw new StorageValidationError(
      "ARCHIVO_VACIO",
      "El archivo seleccionado está vacío. Selecciona un documento válido.",
    );
  }

  const tiposPermitidos = TIPOS_MIME_POR_PERFIL[perfil];
  if (!tiposPermitidos.includes(archivo.type)) {
    const detalleFormato =
      perfil === "convenio-universidad"
        ? "únicamente archivos PDF (application/pdf)"
        : "PDF o imágenes (PNG, JPEG, WebP)";
    throw new StorageValidationError(
      "MIME_NO_PERMITIDO",
      `Formato de archivo no permitido (${archivo.type || "desconocido"}). Se aceptan ${detalleFormato}.`,
    );
  }

  const maxBytes = obtenerTamanoMaximoBytes(maxBytesOpcional);
  if (archivo.size > maxBytes) {
    const maxMb = (maxBytes / (1024 * 1024)).toFixed(1);
    throw new StorageValidationError(
      "TAMANO_EXCEDIDO",
      `El archivo supera el tamaño máximo permitido de ${maxMb} MB.`,
    );
  }
}
