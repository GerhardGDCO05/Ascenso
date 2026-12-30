import { textoVisible } from "@/lib/presentacion";
import { ETIQUETAS_ESTADO_POSTULACION } from "@/components/postulante/postulante-formatters";
import type { BadgeVariant } from "@/components/ui/badge";

export const EYEBROW_EVALUACION_COMITE = "Evaluación y Comité";

export interface EtiquetaBadgeDominio {
  label: string;
  variant: BadgeVariant;
}

function normalizarClave(valor?: string | null): string {
  return valor?.trim().toUpperCase() ?? "";
}

function formatearFallbackLegible(valor: string | null | undefined, defecto: string): string {
  const limpio = textoVisible(valor);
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

const METADATOS_ESTADO_RANKING: Readonly<Record<string, EtiquetaBadgeDominio>> = {
  PROVISIONAL: { label: "Provisional", variant: "warning" },
  CONFIRMADO: { label: "Confirmado", variant: "success" },
};

const METADATOS_CLASIFICACION_RANKING: Readonly<Record<string, EtiquetaBadgeDominio>> = {
  DENTRO_DE_CUPO: { label: "Dentro de cupo", variant: "success" },
  LISTA_DE_ESPERA: { label: "Lista de espera", variant: "info" },
};

const METADATOS_TIPO_CASO_LIMITE: Readonly<Record<string, EtiquetaBadgeDominio>> = {
  EMPATE_POR_CUPO: { label: "Empate por cupo", variant: "warning" },
  EMPATE_POR_PRESUPUESTO: { label: "Empate por presupuesto", variant: "warning" },
  CASO_LIMITE_PRESUPUESTARIO: { label: "Caso límite presupuestario", variant: "primary" },
};

const METADATOS_ESTADO_LISTA_ESPERA: Readonly<Record<string, EtiquetaBadgeDominio>> = {
  EN_ESPERA: { label: "En espera", variant: "neutral" },
  ELEGIBLE_POR_VACANTE: { label: "Elegible por vacante", variant: "warning" },
  PROMOVIDA: { label: "Promovida", variant: "success" },
};

export function badgeEstadoRanking(estado?: string | null): EtiquetaBadgeDominio {
  const clave = normalizarClave(estado);
  return (
    METADATOS_ESTADO_RANKING[clave] ?? {
      label: formatearFallbackLegible(estado, "Provisional"),
      variant: "neutral",
    }
  );
}

export function etiquetaEstadoRanking(estado?: string | null): string {
  return badgeEstadoRanking(estado).label;
}

export function badgeClasificacionRanking(clasificacion?: string | null): EtiquetaBadgeDominio {
  const clave = normalizarClave(clasificacion);
  return (
    METADATOS_CLASIFICACION_RANKING[clave] ?? {
      label: formatearFallbackLegible(clasificacion, "Sin clasificación"),
      variant: "neutral",
    }
  );
}

export function etiquetaClasificacionRanking(clasificacion?: string | null): string {
  return badgeClasificacionRanking(clasificacion).label;
}

export function badgeTipoCasoLimite(tipo?: string | null): EtiquetaBadgeDominio {
  const clave = normalizarClave(tipo);
  return (
    METADATOS_TIPO_CASO_LIMITE[clave] ?? {
      label: formatearFallbackLegible(tipo, "Caso límite"),
      variant: "warning",
    }
  );
}

export function etiquetaTipoCasoLimite(tipo?: string | null): string {
  return badgeTipoCasoLimite(tipo).label;
}

export function badgeEstadoListaEspera(estado?: string | null): EtiquetaBadgeDominio {
  const clave = normalizarClave(estado);
  return (
    METADATOS_ESTADO_LISTA_ESPERA[clave] ?? {
      label: formatearFallbackLegible(estado, "En espera"),
      variant: "neutral",
    }
  );
}

export function etiquetaEstadoListaEspera(estado?: string | null): string {
  return badgeEstadoListaEspera(estado).label;
}
