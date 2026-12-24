import { ETIQUETAS_ESTADO_POSTULACION } from "@/components/postulante/postulante-formatters";

export const EYEBROW_EVALUACION_COMITE = "Evaluación y Comité";

function normalizarClave(valor?: string | null): string {
  return valor?.trim().toUpperCase() ?? "";
}

function formatearFallbackLegible(valor: string | null | undefined, defecto: string): string {
  const limpio = valor?.trim() ?? "";
  if (!limpio) {
    return defecto;
  }

  const palabras = limpio.split(/[_\s]+/).filter(Boolean);
  if (palabras.length === 0) {
    return defecto;
  }

  const texto = palabras.map((parte) => parte.toLowerCase()).join(" ");
  return texto.charAt(0).toUpperCase() + texto.slice(1);
}

const ETIQUETAS_ESTADO_RUBRICA: Readonly<Record<string, string>> = {
  BORRADOR: "Borrador",
  PUBLICADA: "Publicada",
  BLOQUEADA: "Bloqueada",
};

const ETIQUETAS_ESTADO_ASIGNACION: Readonly<Record<string, string>> = {
  PENDIENTE: "Pendiente",
  EN_PROGRESO: "En progreso",
  COMPLETADA: "Completada",
  REASIGNADA_POR_CONFLICTO: "Reasignada por conflicto",
};

const ETIQUETAS_ESTADO_EVALUACION: Readonly<Record<string, string>> = {
  BORRADOR: "Borrador",
  ENVIADA_DEFINITIVA: "Enviada definitiva",
  INVALIDADA_POR_CONFLICTO: "Invalidada por conflicto",
};

const ETIQUETAS_ESTADO_SEGUIMIENTO_CONFLICTO: Readonly<Record<string, string>> = {
  REEMPLAZO_PENDIENTE: "Reemplazo pendiente",
  DELEGACION_PENDIENTE: "Delegación pendiente",
  REEMPLAZADO: "Reemplazado",
  DELEGADO: "Delegado",
};

const ETIQUETAS_TIPO_MIEMBRO: Readonly<Record<string, string>> = {
  INTERNO: "Evaluador Interno",
  EXTERNO: "Evaluador Externo",
};

const ETIQUETAS_ESTADO_CATALOGO: Readonly<Record<string, string>> = {
  ACTIVO: "Activo",
  INACTIVO: "Inactivo",
  SUSPENDIDO: "Suspendido",
  ABIERTA: "Abierta",
  CERRADA: "Cerrada",
  BORRADOR: "Borrador",
  PUBLICADA: "Publicada",
  PROGRAMADA: "Programada",
  EN_EVALUACION: "En evaluación",
  EN_PROGRESO: "En progreso",
  FINALIZADA: "Finalizada",
  CANCELADA: "Cancelada",
};

export function etiquetaEstadoRubrica(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return ETIQUETAS_ESTADO_RUBRICA[clave] ?? formatearFallbackLegible(estado, "Sin estado");
}

export function etiquetaEstadoAsignacion(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return ETIQUETAS_ESTADO_ASIGNACION[clave] ?? formatearFallbackLegible(estado, "En curso");
}

export function etiquetaEstadoEvaluacion(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return ETIQUETAS_ESTADO_EVALUACION[clave] ?? formatearFallbackLegible(estado, "Sin estado");
}

export function etiquetaEstadoPostulacion(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return ETIQUETAS_ESTADO_POSTULACION[clave]?.label ?? formatearFallbackLegible(estado, "Sin estado");
}

export function etiquetaEstadoSeguimientoConflicto(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return (
    ETIQUETAS_ESTADO_SEGUIMIENTO_CONFLICTO[clave] ??
    formatearFallbackLegible(estado, "En seguimiento")
  );
}

export function etiquetaTipoMiembro(tipo?: string | null): string {
  const clave = normalizarClave(tipo);
  return ETIQUETAS_TIPO_MIEMBRO[clave] ?? formatearFallbackLegible(tipo, "Evaluador");
}

export function etiquetaEstadoCatalogo(estado?: string | null): string {
  const clave = normalizarClave(estado);
  return ETIQUETAS_ESTADO_CATALOGO[clave] ?? formatearFallbackLegible(estado, "Disponible");
}
