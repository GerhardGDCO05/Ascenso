import { textoVisible } from "@/lib/presentacion";
import type { BadgeVariant } from "@/components/ui/badge";
import type {
  CondicionAcademicaCodigo,
  EstadoBorradorCodigo,
  EstadoCivilCodigo,
  EstadoDocumentoPostulacionCodigo,
  EstadoPerfilCodigo,
  EstadoPostulacionCodigo,
  OcupacionCodigo,
  ParentescoCodigo,
} from "@/lib/api/ms-pos/postulante.types";

const FORMATEADOR_FECHA = new Intl.DateTimeFormat("es-ES", {
  day: "2-digit",
  month: "short",
  year: "numeric",
});

const FORMATEADOR_FECHA_HORA = new Intl.DateTimeFormat("es-ES", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
});

const FORMATEADOR_MONEDA = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function formatearFechaCorta(valor?: string | null): string {
  if (!valor) return "—";
  const fecha = new Date(valor);
  if (Number.isNaN(fecha.getTime())) return "—";
  return FORMATEADOR_FECHA.format(fecha).replace(".", "");
}

export function formatearFechaHoraCorta(valor?: string | null): string {
  if (!valor) return "—";
  const fecha = new Date(valor);
  if (Number.isNaN(fecha.getTime())) return "—";
  return FORMATEADOR_FECHA_HORA.format(fecha).replace(".", "").replace(",", " ·");
}

export function formatearMonedaUsd(valor?: number | null): string {
  if (valor === null || valor === undefined || Number.isNaN(valor)) return "$0.00";
  return FORMATEADOR_MONEDA.format(valor);
}

export function formatearTamanoArchivo(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes <= 0) return "0 KB";
  const kb = bytes / 1024;
  if (kb < 1024) {
    return `${Math.max(1, Math.round(kb))} KB`;
  }
  return `${(kb / 1024).toFixed(1)} MB`;
}

export function formatearTiempoRelativo(valor?: string | null): string {
  if (!valor) return "Sin cambios recientes";
  const fecha = new Date(valor);
  if (Number.isNaN(fecha.getTime())) return "Sin cambios recientes";
  const diffMs = Date.now() - fecha.getTime();
  const minutos = Math.floor(diffMs / 60_000);
  if (minutos < 1) return "Hace un momento";
  if (minutos < 60) return `Hace ${minutos} min`;
  const horas = Math.floor(minutos / 60);
  if (horas < 24) return `Hace ${horas} ${horas === 1 ? "hora" : "horas"}`;
  const dias = Math.floor(horas / 24);
  if (dias === 1) return "Ayer";
  if (dias < 7) return `Hace ${dias} días`;
  return formatearFechaCorta(valor);
}

export const ETIQUETAS_ESTADO_CIVIL: Record<EstadoCivilCodigo, string> = {
  SOLTERO: "Soltero/a",
  CASADO: "Casado/a",
  DIVORCIADO: "Divorciado/a",
  VIUDO: "Viudo/a",
};

export const ETIQUETAS_OCUPACION: Record<OcupacionCodigo, string> = {
  EMPLEADO: "Empleado/a",
  INDEPENDIENTE: "Trabajador/a independiente",
  ESTUDIANTE: "Estudiante",
  LABORES_HOGAR: "Labores del hogar",
  JUBILADO: "Jubilado/a",
  NO_TRABAJA: "No trabaja actualmente",
  OTRO: "Otra ocupación",
};

export const OCUPACIONES_SI_TRABAJA: readonly OcupacionCodigo[] = [
  "EMPLEADO",
  "INDEPENDIENTE",
  "OTRO",
];

export const OCUPACIONES_NO_TRABAJA: readonly OcupacionCodigo[] = [
  "ESTUDIANTE",
  "LABORES_HOGAR",
  "JUBILADO",
  "NO_TRABAJA",
  "OTRO",
];

export const TODAS_LAS_OCUPACIONES: readonly OcupacionCodigo[] = [
  "EMPLEADO",
  "INDEPENDIENTE",
  "ESTUDIANTE",
  "LABORES_HOGAR",
  "JUBILADO",
  "NO_TRABAJA",
  "OTRO",
];

export const ETIQUETAS_PARENTESCO: Record<ParentescoCodigo, string> = {
  MADRE: "Madre",
  PADRE: "Padre",
  HERMANO: "Hermano/a",
  HIJO: "Hijo/a",
  PAREJA: "Pareja",
  OTRO: "Otro familiar",
};

export const TODOS_LOS_PARENTESCOS: readonly ParentescoCodigo[] = [
  "MADRE",
  "PADRE",
  "HERMANO",
  "HIJO",
  "PAREJA",
  "OTRO",
];

export const ETIQUETAS_CONDICION_ACADEMICA: Record<CondicionAcademicaCodigo, string> = {
  ADMITIDO: "Admitido",
  MATRICULADO: "Matriculado",
};

export const ETIQUETAS_ESTADO_PERFIL: Record<
  EstadoPerfilCodigo,
  { label: string; variant: BadgeVariant }
> = {
  INCOMPLETO: { label: "Perfil incompleto", variant: "warning" },
  COMPLETO: { label: "Perfil completo", variant: "success" },
};

export const ETIQUETAS_ESTADO_BORRADOR: Record<
  EstadoBorradorCodigo,
  { label: string; variant: BadgeVariant }
> = {
  EN_PROGRESO: { label: "Borrador en progreso", variant: "warning" },
  ENVIADO: { label: "Enviado", variant: "success" },
  DESCARTADO: { label: "Descartado", variant: "neutral" },
};

export const ETIQUETAS_ESTADO_POSTULACION: Record<
  string,
  { label: string; variant: BadgeVariant }
> = {
  RECIBIDA: { label: "Recibida", variant: "neutral" },
  EN_VERIFICACION: { label: "En verificación", variant: "info" },
  EN_EVALUACION: { label: "En evaluación", variant: "primary" },
  NO_ELEGIBLE: { label: "No elegible", variant: "danger" },
  OTORGADA: { label: "Otorgada", variant: "success" },
  RECHAZADA: { label: "Rechazada", variant: "danger" },
  RETIRADA: { label: "Retirada", variant: "neutral" },
};

export function obtenerEstadoPostulacionMeta(estado: EstadoPostulacionCodigo | string): {
  label: string;
  variant: BadgeVariant;
} {
  const clave = estado.trim().toUpperCase();
  return (
    ETIQUETAS_ESTADO_POSTULACION[clave] ?? {
      label: formatearTextoTitulo(clave),
      variant: "neutral",
    }
  );
}

export const ETIQUETAS_ESTADO_DOCUMENTO: Record<
  string,
  { label: string; variant: BadgeVariant }
> = {
  CARGADO: { label: "Cargado", variant: "neutral" },
  EN_REVISION: { label: "En revisión", variant: "info" },
  APROBADO: { label: "Aprobado", variant: "success" },
  RECHAZADO: { label: "Rechazado · Requiere subsanación", variant: "danger" },
  CORREGIDO: { label: "Corregido · En revisión", variant: "primary" },
  NO_SUBSANADO: { label: "No subsanado", variant: "danger" },
};

export function obtenerEstadoDocumentoMeta(
  estado: EstadoDocumentoPostulacionCodigo | string,
): { label: string; variant: BadgeVariant } {
  const clave = estado.trim().toUpperCase();
  return (
    ETIQUETAS_ESTADO_DOCUMENTO[clave] ?? {
      label: formatearTextoTitulo(clave),
      variant: "neutral",
    }
  );
}

export function formatearTextoTitulo(valor: string): string {
  return valor
    .trim()
    .split(/[_\s]+/)
    .filter(Boolean)
    .map((parte) => parte.charAt(0).toUpperCase() + parte.slice(1).toLowerCase())
    .join(" ");
}

const MIME_A_ETIQUETA: Record<string, string> = {
  "application/pdf": "PDF",
  "image/jpeg": "JPG",
  "image/jpg": "JPG",
  "image/png": "PNG",
};

const MIME_A_EXTENSION: Record<string, string> = {
  "application/pdf": ".pdf",
  "image/jpeg": ".jpg,.jpeg",
  "image/jpg": ".jpg,.jpeg",
  "image/png": ".png",
};

export function obtenerEtiquetasFormatos(tiposMime: readonly string[]): string[] {
  const etiquetas = tiposMime.map((mime) => {
    const normalizado = mime.trim().toLowerCase();
    return MIME_A_ETIQUETA[normalizado] ?? normalizado.split("/").pop()?.toUpperCase() ?? "Archivo";
  });
  return Array.from(new Set(etiquetas));
}

export function obtenerAcceptFormatos(tiposMime: readonly string[]): string {
  if (tiposMime.length === 0) {
    return ".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png";
  }
  const tokens: string[] = [];
  for (const mime of tiposMime) {
    const normalizado = mime.trim().toLowerCase();
    tokens.push(normalizado);
    const extensiones = MIME_A_EXTENSION[normalizado];
    if (extensiones) {
      tokens.push(extensiones);
    }
  }
  return Array.from(new Set(tokens)).join(",");
}

export function validarArchivoContraRequisito(
  archivo: File,
  tiposMimePermitidos: readonly string[],
  tamanioMaximoMb: number,
): string | null {
  const limiteBytes = tamanioMaximoMb * 1024 * 1024;
  if (archivo.size <= 0) {
    return "El archivo seleccionado está vacío. Elige un documento válido.";
  }
  if (archivo.size > limiteBytes) {
    return `El archivo supera el límite máximo permitido de ${tamanioMaximoMb} MB para este requisito.`;
  }

  if (tiposMimePermitidos.length > 0) {
    const permitidos = new Set(tiposMimePermitidos.map((m) => m.trim().toLowerCase()));
    const mimeArchivo = archivo.type.trim().toLowerCase();
    const nombreMinusculas = archivo.name.toLowerCase();

    const extensionCoincide =
      (nombreMinusculas.endsWith(".pdf") && permitidos.has("application/pdf")) ||
      ((nombreMinusculas.endsWith(".jpg") || nombreMinusculas.endsWith(".jpeg")) &&
        (permitidos.has("image/jpeg") || permitidos.has("image/jpg"))) ||
      (nombreMinusculas.endsWith(".png") && permitidos.has("image/png"));

    if (!permitidos.has(mimeArchivo) && !extensionCoincide) {
      const etiquetas = obtenerEtiquetasFormatos(tiposMimePermitidos).join(", ");
      return `Formato no permitido. Sube un archivo en formato ${etiquetas}.`;
    }
  }

  return null;
}

const ETIQUETAS_REGLA_ELEGIBILIDAD: Record<string, string> = {
  PROMEDIO_MINIMO: "Promedio académico",
  PROMEDIO: "Promedio académico",
  EDAD: "Edad del postulante",
  EDAD_RANGO: "Edad del postulante",
  EDAD_POSTULANTE: "Edad del postulante",
  INGRESO_FAMILIAR: "Ingreso familiar mensual",
  TOPE_INGRESO_FAMILIAR: "Ingreso familiar mensual",
  UNIVERSIDAD_ELEGIBLE: "Universidad aliada",
  UNIVERSIDAD_CONVENIO_VIGENTE: "Universidad aliada",
  UNIVERSIDAD: "Universidad aliada",
  CARRERA_ELEGIBLE: "Carrera elegible",
  CARRERA: "Carrera elegible",
  CONDICION_ACADEMICA: "Condición académica",
  NO_DOBLE_BENEFICIO: "Compatibilidad de becas",
};

export function obtenerEtiquetaReglaElegibilidad(codigo: string): string {
  const clave = codigo.trim().toUpperCase();
  return ETIQUETAS_REGLA_ELEGIBILIDAD[clave] ?? formatearTextoTitulo(clave);
}

const UUID_PATTERN = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;
const REF_INTERNA_PATTERN = /\s*\((?:DEC-\d+|RF-[\d.]+)\)/gi;

const OTORGAMIENTO_INTERNO_PATTERN = /Otorgamiento confirmado por MS-BEC\s*\[Idempotency-Key:[^\]]*\]/gi;

export function sanitizarTextoSinUuids(
  texto: string | null | undefined,
  mapaNombres?: ReadonlyMap<string, string>,
): string {
  if (!texto) return "";
  const descripcion = texto
    .replace(OTORGAMIENTO_INTERNO_PATTERN, "Otorgamiento de beca confirmado.")
    .replace(REF_INTERNA_PATTERN, "")
    .replace(UUID_PATTERN, (match) => {
      if (mapaNombres) {
        const encontrado =
          mapaNombres.get(match) ??
          mapaNombres.get(match.toLowerCase()) ??
          mapaNombres.get(match.toUpperCase());
        if (encontrado) return encontrado;
      }
      return "el registro correspondiente";
    })
    .trim();
  return textoVisible(descripcion);
}

export function humanizarValorReglaElegibilidad(
  texto: string | null | undefined,
  codigo: string,
  mapaNombres?: ReadonlyMap<string, string>,
): string {
  const limpio = sanitizarTextoSinUuids(texto, mapaNombres);
  if (!limpio) return "—";

  const esIngreso = codigo.trim().toUpperCase().includes("INGRESO");
  let resultado = limpio
    .replace(/\bSIN_REGISTRO\b/g, "Sin registro")
    .replace(/\bNO_REQUERIDA\b/g, "No requerida")
    .replace(/\bINACTIVA\b/g, "inactiva")
    .replace(/\bSUSPENDIDA\b/g, "suspendida")
    .replace(/\bMATRICULADO\b/g, "Matriculado")
    .replace(/\bADMITIDO\b/g, "Admitido")
    .replace(/\bACTIVA\b/g, "activa")
    .replace(/\bVIGENTE\b/g, "vigente")
    .replace(/(\d+)\.\.(\d+)/g, "$1 a $2")
    .replace(/\b1\s+permitida\(s\)/gi, "1 permitida")
    .replace(/(\d+)\s+permitida\(s\)/gi, "$1 permitidas");

  if (esIngreso) {
    const matchMax = resultado.match(/^<=\s*(\d+(?:[.,]\d+)?)$/);
    if (matchMax && matchMax[1]) {
      const monto = Number(matchMax[1].replace(",", "."));
      if (!Number.isNaN(monto)) {
        return `Máximo ${formatearMonedaUsd(monto)}`;
      }
    }

    const matchSoloNumero = resultado.match(/^(\d+(?:[.,]\d+)?)$/);
    if (matchSoloNumero && matchSoloNumero[1]) {
      const monto = Number(matchSoloNumero[1].replace(",", "."));
      if (!Number.isNaN(monto)) {
        return formatearMonedaUsd(monto);
      }
    }
  }

  resultado = resultado
    .replace(/^>=\s*(\d+(?:[.,]\d+)?)$/, "Mínimo $1")
    .replace(/^<=\s*(\d+(?:[.,]\d+)?)$/, "Máximo $1");

  return resultado;
}
