import type { BadgeVariant } from "@/components/ui/badge";
import type {
  BecaDto,
  ConsecuenciaPermanencia,
  DestinatarioPago,
  EstadoBeca,
  EstadoCompromiso,
  EstadoConsecuencia,
  EstadoDesembolso,
  EstadoIncidencia,
  EstadoMatricula,
  EstadoOferta,
  EstadoPausa,
  EstadoPlanDesembolso,
  EstadoReporteAcademico,
  EstadoRenovacion,
  FrecuenciaDesembolso,
  FuenteReporte,
  TipoCierreBeca,
  TipoCondicionPermanencia,
  TipoEntidadHistorial,
  TipoIncidenciaDesembolso,
  TipoPausa,
} from "@/lib/api/ms-becas/types";

export function puedeEntregarReporte(beca: BecaDto, esBecario: boolean): boolean {
  return esBecario && (
    beca.estado === "ACTIVA" ||
    (beca.estado === "SUSPENDIDA" && beca.suspensionVigente?.tipoSuspension === "PAUSA_APLAZAMIENTO")
  );
}

type MapaNumerico = Readonly<Record<number, string>>;

export const ESTADO_BECA_POR_NUMERO: MapaNumerico = {
  1: "OTORGADA",
  2: "ACTIVA",
  3: "SUSPENDIDA",
  4: "RENOVADA",
  5: "CONCLUIDA",
  6: "REVOCADA",
};

export const TIPO_CIERRE_BECA_POR_NUMERO: MapaNumerico = {
  1: "OFERTA_RECHAZADA",
  2: "OFERTA_EXPIRADA",
  3: "OFERTA_ANULADA",
  4: "REVOCACION_DEFINITIVA",
};

export const ESTADO_OFERTA_POR_NUMERO: MapaNumerico = {
  1: "PENDIENTE_RESPUESTA",
  2: "ACEPTADA",
  3: "RECHAZADA_POR_POSTULANTE",
  4: "EXPIRADA",
  5: "ANULADA_POR_COORDINACION",
};

export const ESTADO_COMPROMISO_POR_NUMERO: MapaNumerico = {
  1: "PENDIENTE_CARGA",
  2: "EN_REVISION",
  3: "APROBADO",
  4: "RECHAZADO",
};

export const ESTADO_RENOVACION_POR_NUMERO: MapaNumerico = {
  1: "SOLICITADA_EN_CURSO",
  2: "APROBADA",
  3: "RECHAZADA",
  4: "EXPIRADA_CONCLUIDA",
};

export const ESTADO_PAUSA_POR_NUMERO: MapaNumerico = {
  1: "SOLICITADA",
  2: "EN_REVISION",
  3: "APROBADA_ACTIVA",
  4: "RECHAZADA",
  5: "REACTIVADA",
};

export const TIPO_PAUSA_POR_NUMERO: MapaNumerico = {
  1: "PAUSA",
  2: "APLAZAMIENTO",
};

export const ESTADO_REPORTE_POR_NUMERO: MapaNumerico = {
  1: "ENTREGADO",
  2: "EN_REVISION",
  3: "APROBADO",
  4: "RECHAZADO",
};

export const ESTADO_MATRICULA_POR_NUMERO: MapaNumerico = {
  1: "MATRICULADO",
  2: "NO_MATRICULADO",
  3: "RETIRADO",
};

export const FUENTE_REPORTE_POR_NUMERO: MapaNumerico = {
  1: "BECARIO",
  2: "UNIVERSIDAD",
};

export const CONSECUENCIA_POR_NUMERO: MapaNumerico = {
  1: "LLAMADO_ATENCION",
  2: "SUSPENSION",
  3: "REVOCACION",
};

export const ESTADO_CONSECUENCIA_POR_NUMERO: MapaNumerico = {
  1: "PENDIENTE_CONFIRMACION",
  2: "CONFIRMADA",
  3: "RECHAZADA",
};

export const TIPO_CONDICION_POR_NUMERO: MapaNumerico = {
  1: "PROMEDIO_MINIMO",
  2: "MATERIAS_MINIMAS_APROBADAS",
  3: "MAXIMO_MATERIAS_REPROBADAS",
  4: "HORAS_SERVICIO_POR_PERIODO",
};

export const ESTADO_DESEMBOLSO_POR_NUMERO: MapaNumerico = {
  1: "PROGRAMADO",
  2: "EN_PROCESO",
  3: "PAGADO_CONFIRMADO",
  4: "FALLIDO",
  5: "DEVUELTO",
  6: "SUSPENDIDO",
  7: "CANCELADO",
};

export const ESTADO_PLAN_DESEMBOLSO_POR_NUMERO: MapaNumerico = {
  1: "PROGRAMADO",
  2: "SUSPENDIDO",
  3: "COMPLETADO",
  4: "CANCELADO",
};

export const FRECUENCIA_DESEMBOLSO_POR_NUMERO: MapaNumerico = {
  1: "MENSUAL",
  2: "SEMESTRAL",
};

export const DESTINATARIO_PAGO_POR_NUMERO: MapaNumerico = {
  1: "BECARIO",
  2: "INSTITUCION",
};

export const TIPO_ENTIDAD_HISTORIAL_POR_NUMERO: MapaNumerico = {
  1: "BECA",
  2: "OFERTA_BECA",
  3: "COMPROMISO_BECARIO",
};

export const TIPO_INCIDENCIA_POR_NUMERO: MapaNumerico = {
  1: "FALLO_BANCARIO",
  2: "DEVOLUCION_BANCARIA",
};

export const ESTADO_INCIDENCIA_POR_NUMERO: MapaNumerico = {
  1: "ABIERTA",
  2: "RESUELTA",
};

/**
 * Convierte un nombre PascalCase o un código de dominio al formato
 * MAYÚSCULAS_CON_GUIONES usado por los contratos de becas.
 */
export function aCodigoEnum(valor: string): string {
  const limpio = valor.trim();
  if (!limpio) return "";

  if (/^[A-Z0-9_]+$/.test(limpio)) {
    return limpio;
  }

  return limpio
    .replace(/([a-z0-9])([A-Z])/g, "$1_$2")
    .replace(/([A-Z]+)([A-Z][a-z])/g, "$1_$2")
    .replace(/[\s-]+/g, "_")
    .toUpperCase();
}

function normalizarConMapa(valor: unknown, mapa: MapaNumerico): string {
  if (typeof valor === "number" && Number.isFinite(valor)) {
    return mapa[Math.trunc(valor)] ?? String(valor);
  }

  if (typeof valor === "string") {
    const limpio = valor.trim();
    if (!limpio) return "";
    if (/^\d+$/.test(limpio)) {
      return mapa[Number(limpio)] ?? limpio;
    }
    return aCodigoEnum(limpio);
  }

  return "";
}

export function normalizarEstadoBeca(valor: unknown): EstadoBeca | string {
  const codigo = normalizarConMapa(valor, ESTADO_BECA_POR_NUMERO);
  return codigo || "";
}

export function normalizarTipoCierreBeca(valor: unknown): TipoCierreBeca | string | null {
  if (valor === null || valor === undefined || valor === "") return null;
  return normalizarConMapa(valor, TIPO_CIERRE_BECA_POR_NUMERO);
}

export function normalizarEstadoOferta(valor: unknown): EstadoOferta | string {
  return normalizarConMapa(valor, ESTADO_OFERTA_POR_NUMERO);
}

export function normalizarEstadoCompromiso(valor: unknown): EstadoCompromiso | string {
  return normalizarConMapa(valor, ESTADO_COMPROMISO_POR_NUMERO);
}

export function normalizarEstadoRenovacion(valor: unknown): EstadoRenovacion {
  return normalizarConMapa(valor, ESTADO_RENOVACION_POR_NUMERO) as EstadoRenovacion;
}

export function normalizarEstadoPausa(valor: unknown): EstadoPausa | string {
  return normalizarConMapa(valor, ESTADO_PAUSA_POR_NUMERO);
}

export function normalizarTipoPausa(valor: unknown): TipoPausa | string {
  return normalizarConMapa(valor, TIPO_PAUSA_POR_NUMERO);
}

export function normalizarEstadoReporte(valor: unknown): EstadoReporteAcademico {
  return normalizarConMapa(valor, ESTADO_REPORTE_POR_NUMERO) as EstadoReporteAcademico;
}

export function normalizarEstadoMatricula(valor: unknown): EstadoMatricula {
  return normalizarConMapa(valor, ESTADO_MATRICULA_POR_NUMERO) as EstadoMatricula;
}

export function normalizarFuenteReporte(valor: unknown): FuenteReporte {
  return normalizarConMapa(valor, FUENTE_REPORTE_POR_NUMERO) as FuenteReporte;
}

export function normalizarConsecuencia(valor: unknown): ConsecuenciaPermanencia | null {
  if (valor === null || valor === undefined || valor === "") return null;
  return normalizarConMapa(valor, CONSECUENCIA_POR_NUMERO) as ConsecuenciaPermanencia;
}

export function normalizarEstadoConsecuencia(valor: unknown): EstadoConsecuencia {
  return normalizarConMapa(valor, ESTADO_CONSECUENCIA_POR_NUMERO) as EstadoConsecuencia;
}

export function normalizarTipoCondicion(valor: unknown): TipoCondicionPermanencia {
  return normalizarConMapa(valor, TIPO_CONDICION_POR_NUMERO) as TipoCondicionPermanencia;
}

export function normalizarEstadoDesembolso(valor: unknown): EstadoDesembolso | string {
  return normalizarConMapa(valor, ESTADO_DESEMBOLSO_POR_NUMERO);
}

export function normalizarEstadoPlanDesembolso(valor: unknown): EstadoPlanDesembolso | string {
  return normalizarConMapa(valor, ESTADO_PLAN_DESEMBOLSO_POR_NUMERO);
}

export function normalizarFrecuenciaDesembolso(valor: unknown): FrecuenciaDesembolso | string {
  return normalizarConMapa(valor, FRECUENCIA_DESEMBOLSO_POR_NUMERO);
}

export function normalizarDestinatarioPago(valor: unknown): DestinatarioPago | string {
  return normalizarConMapa(valor, DESTINATARIO_PAGO_POR_NUMERO);
}

export function normalizarTipoEntidadHistorial(valor: unknown): TipoEntidadHistorial | string {
  return normalizarConMapa(valor, TIPO_ENTIDAD_HISTORIAL_POR_NUMERO);
}

export function normalizarTipoIncidencia(valor: unknown): TipoIncidenciaDesembolso | string {
  return normalizarConMapa(valor, TIPO_INCIDENCIA_POR_NUMERO);
}

export function normalizarEstadoIncidencia(valor: unknown): EstadoIncidencia | string {
  return normalizarConMapa(valor, ESTADO_INCIDENCIA_POR_NUMERO);
}

const ETIQUETAS: Readonly<Record<string, string>> = {
  // Becas
  TOTAL: "Total",
  PARCIAL: "Parcial",
  MONTO_FIJO: "Monto fijo",
  OTORGADA: "Otorgada",
  ACTIVA: "Activa",
  SUSPENDIDA: "Suspendida",
  RENOVADA: "Renovada",
  CONCLUIDA: "Concluida",
  REVOCADA: "Revocada",
  OFERTA_RECHAZADA: "Oferta rechazada",
  OFERTA_EXPIRADA: "Oferta expirada",
  OFERTA_ANULADA: "Oferta anulada",
  REVOCACION_DEFINITIVA: "Revocación definitiva",
  // Ofertas y compromisos
  PENDIENTE_RESPUESTA: "Pendiente de respuesta",
  ACEPTADA: "Aceptada",
  RECHAZADA_POR_POSTULANTE: "Rechazada por el postulante",
  EXPIRADA: "Expirada",
  ANULADA_POR_COORDINACION: "Anulada por coordinación",
  PENDIENTE_CARGA: "Pendiente de carga",
  EN_REVISION: "En revisión",
  APROBADA: "Aprobada",
  APROBADA_ACTIVA: "Aprobada y activa",
  APROBADO: "Aprobado",
  RECHAZADA: "Rechazada",
  RECHAZADO: "Rechazado",
  // Renovaciones
  SOLICITADA_EN_CURSO: "Solicitada en curso",
  EXPIRADA_CONCLUIDA: "Expirada concluida",
  // Pausas
  SOLICITADA: "Solicitada",
  REACTIVADA: "Reactivada",
  PAUSA: "Pausa",
  APLAZAMIENTO: "Aplazamiento",
  // Seguimiento académico
  ENTREGADO: "Entregado",
  MATRICULADO: "Matriculado",
  NO_MATRICULADO: "No matriculado",
  RETIRADO: "Retirado",
  BECARIO: "Becario",
  UNIVERSIDAD: "Universidad",
  LLAMADO_ATENCION: "Llamado de atención",
  SUSPENSION: "Suspensión",
  REVOCACION: "Revocación",
  PENDIENTE_CONFIRMACION: "Pendiente de confirmación",
  CONFIRMADA: "Confirmada",
  PROMEDIO_MINIMO: "Promedio mínimo",
  MATERIAS_MINIMAS_APROBADAS: "Materias mínimas aprobadas",
  MAXIMO_MATERIAS_REPROBADAS: "Máximo de materias reprobadas",
  HORAS_SERVICIO_POR_PERIODO: "Horas de servicio por periodo",
  // Desembolsos
  PROGRAMADO: "Programado",
  EN_PROCESO: "En proceso",
  PAGADO_CONFIRMADO: "Pagado confirmado",
  FALLIDO: "Fallido",
  DEVUELTO: "Devuelto",
  SUSPENDIDO: "Suspendido",
  CANCELADO: "Cancelado",
  COMPLETADO: "Completado",
  MENSUAL: "Mensual",
  SEMESTRAL: "Semestral",
  INSTITUCION: "Institución",
  TRANSFERENCIA_BANCARIA: "Transferencia bancaria",
  AHORRO: "Ahorro",
  CORRIENTE: "Corriente",
  // Historial e incidencias
  BECA: "Beca",
  OFERTA_BECA: "Oferta de beca",
  COMPROMISO_BECARIO: "Compromiso del becario",
  FALLO_BANCARIO: "Fallo bancario",
  DEVOLUCION_BANCARIA: "Devolución bancaria",
  ABIERTA: "Abierta",
  RESUELTA: "Resuelta",
  MANUAL: "Manual",
  INCUMPLIMIENTO_ACADEMICO: "Incumplimiento académico",
  PAUSA_APLAZAMIENTO: "Pausa o aplazamiento",
  ACTIVO: "Activo",
  REEMPLAZADO: "Reemplazado",
  VIGENTE: "Vigente",
  LEVANTADA: "Levantada",
  // Configuración
  PARAMETRO: "Parámetro",
  REGLA: "Regla",
  ESTADO: "Estado",
  CONDICION: "Condición",
};

const VARIANTES_ESTADO: Readonly<Record<string, BadgeVariant>> = {
  ACTIVA: "success",
  ACEPTADA: "success",
  APROBADA: "success",
  APROBADA_ACTIVA: "success",
  APROBADO: "success",
  APROBADA_RENOVACION: "success",
  PAGADO_CONFIRMADO: "success",
  COMPLETADO: "success",
  REACTIVADA: "success",
  CONFIRMADA: "success",
  RESUELTA: "success",
  ACTIVO: "success",
  VIGENTE: "success",
  PENDIENTE_RESPUESTA: "warning",
  PENDIENTE_CARGA: "warning",
  PENDIENTE_CONFIRMACION: "warning",
  SOLICITADA: "warning",
  SOLICITADA_EN_CURSO: "warning",
  EN_REVISION: "warning",
  EN_PROCESO: "warning",
  PROGRAMADO: "info",
  ENTREGADO: "info",
  OTORGADA: "info",
  RENOVADA: "info",
  MATRICULADO: "info",
  RECHAZADA: "danger",
  RECHAZADO: "danger",
  RECHAZADA_POR_POSTULANTE: "danger",
  ANULADA_POR_COORDINACION: "danger",
  EXPIRADA: "danger",
  EXPIRADA_CONCLUIDA: "danger",
  REVOCADA: "danger",
  FALLIDO: "danger",
  DEVUELTO: "danger",
  CANCELADO: "danger",
  REVOCACION: "danger",
  CONCLUIDA: "neutral",
  SUSPENDIDA: "warning",
  SUSPENDIDO: "warning",
};

export function etiquetaCodigo(codigo?: string | null): string {
  if (!codigo) return "—";
  const normalizado = aCodigoEnum(codigo);
  return ETIQUETAS[normalizado] ?? normalizado.replace(/_/g, " ").toLowerCase();
}

export function varianteEstado(codigo?: string | null): BadgeVariant {
  if (!codigo) return "neutral";
  return VARIANTES_ESTADO[aCodigoEnum(codigo)] ?? "neutral";
}

/**
 * Valor de formulario que el enlazador de modelos de becas acepta para el
 * enum EstadoMatricula. Se envían los nombres exactos del enum para evitar
 * ambigüedades con el código `NO_MATRICULADO`.
 */
export function estadoMatriculaParaFormulario(estado: EstadoMatricula): string {
  switch (estado) {
    case "NO_MATRICULADO":
      return "NoMatriculado";
    case "RETIRADO":
      return "Retirado";
    default:
      return "Matriculado";
  }
}
