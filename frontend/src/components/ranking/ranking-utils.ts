import {
  formatearMonedaUsd as formatearMonedaUsdBase,
  truncarGuid,
} from "@/lib/api/ms-prg/formatters";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";

export type TabRanking = "consolidacion" | "ranking" | "lista-espera";

export const TABS_RANKING_VALIDOS: readonly TabRanking[] = [
  "consolidacion",
  "ranking",
  "lista-espera",
];

export const LONGITUD_MIN_COMENTARIO_DISCREPANCIA = 10;
export const LONGITUD_MAX_COMENTARIO_DISCREPANCIA = 1000;
export const LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE = 10;
export const LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE = 1000;
export const LONGITUD_MAX_MOTIVO_VACANTE = 500;
export const LONGITUD_MAX_MOTIVO_PROMOCION = 500;

const FORMATO_FECHA_HORA_CARACAS = new Intl.DateTimeFormat("es-VE", {
  timeZone: "America/Caracas",
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
});

const FORMATO_FECHA_CARACAS = new Intl.DateTimeFormat("es-VE", {
  timeZone: "America/Caracas",
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
});

const FORMATO_HORA_CARACAS = new Intl.DateTimeFormat("es-VE", {
  timeZone: "America/Caracas",
  hour: "2-digit",
  minute: "2-digit",
});

export function normalizarTabRanking(valor?: string | null): TabRanking {
  const limpio = valor?.trim().toLowerCase() ?? "";
  if (limpio === "ranking" || limpio === "lista-espera" || limpio === "consolidacion") {
    return limpio;
  }
  return "consolidacion";
}

export function formatearMonedaUsd(monto?: number | null): string {
  if (monto === null || monto === undefined || !Number.isFinite(monto)) {
    return "—";
  }
  return formatearMonedaUsdBase(monto);
}

export function formatearPuntaje(puntaje?: number | null): string {
  if (puntaje === null || puntaje === undefined || !Number.isFinite(puntaje)) {
    return "—";
  }
  return puntaje.toFixed(2);
}

export function formatearFechaHoraCaracas(iso?: string | null): string {
  if (!iso) {
    return "—";
  }
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return "—";
  }
  return FORMATO_FECHA_HORA_CARACAS.format(fecha);
}

export function formatearFechaCaracas(iso?: string | null): string {
  if (!iso) {
    return "—";
  }
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return "—";
  }
  return FORMATO_FECHA_CARACAS.format(fecha);
}

export function formatearHoraCaracas(iso?: string | null): string {
  if (!iso) {
    return "—";
  }
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return "—";
  }
  return FORMATO_HORA_CARACAS.format(fecha);
}

export function validarComentarioDiscrepancia(comentario: string): string | null {
  const limpio = comentario.trim();
  if (limpio.length === 0) {
    return "Ingresa un comentario de revisión de discrepancia.";
  }
  if (
    limpio.length < LONGITUD_MIN_COMENTARIO_DISCREPANCIA ||
    limpio.length > LONGITUD_MAX_COMENTARIO_DISCREPANCIA
  ) {
    return `El comentario de revisión debe tener entre ${LONGITUD_MIN_COMENTARIO_DISCREPANCIA} y ${LONGITUD_MAX_COMENTARIO_DISCREPANCIA} caracteres.`;
  }
  return null;
}

export function validarJustificacionCasoLimite(justificacion: string): string | null {
  const limpio = justificacion.trim();
  if (limpio.length === 0) {
    return "Ingresa la justificación de la decisión de desempate o caso límite.";
  }
  if (
    limpio.length < LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE ||
    limpio.length > LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE
  ) {
    return `La justificación debe tener entre ${LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE} y ${LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE} caracteres.`;
  }
  return null;
}

export function validarMotivoOpcionalListaEspera(
  motivo: string,
  maximo: number,
  etiqueta: string,
): string | null {
  const limpio = motivo.trim();
  if (limpio.length > maximo) {
    return `El ${etiqueta} no puede superar los ${maximo} caracteres.`;
  }
  return null;
}

export function resolverEtiquetaPostulacion(
  postulacionId: string,
  codigosPorPostulacion: ReadonlyMap<string, string>,
): string {
  const clave = postulacionId.trim().toLowerCase();
  const codigo = codigosPorPostulacion.get(clave);
  if (codigo && codigo.trim().length > 0) {
    return codigo;
  }
  return `Referencia ${truncarGuid(postulacionId)}`;
}

export function resolverEtiquetaActorInterno(
  usuarioId: string | null | undefined,
  resolverNombre: (id?: string | null) => string | null,
): string {
  if (!usuarioId || !usuarioId.trim()) {
    return "—";
  }
  const nombre = resolverNombre(usuarioId);
  if (nombre && nombre.trim().length > 0) {
    return nombre;
  }
  return `Referencia ${truncarGuid(usuarioId)}`;
}

export function esErrorListaEsperaSinCandidatos(error: unknown): boolean {
  if (!(error instanceof ApiProblemError)) {
    return false;
  }
  if (error.status !== 404) {
    return false;
  }
  const codigo = error.codigo?.trim().toUpperCase();
  return codigo === "LISTA_ESPERA_SIN_CANDIDATOS" || !codigo;
}

interface MensajeErrorRanking {
  title: string;
  detail: string;
}

const MENSAJES_ERROR_RANKING: Record<string, MensajeErrorRanking> = {
  EVALUACIONES_PENDIENTES: {
    title: "Evaluaciones pendientes por completar",
    detail:
      "Aún existen asignaciones de evaluación pendientes o postulaciones sin consolidar. Completa todas las evaluaciones antes de continuar.",
  },
  EVALUACIONES_INSUFICIENTES: {
    title: "Evaluaciones definitivas insuficientes",
    detail:
      "La postulación no alcanza el mínimo requerido de evaluaciones definitivas y no cuenta con una Excepción de Evaluador Único autorizada.",
  },
  RANKING_YA_CONFIRMADO: {
    title: "Ranking definitivo ya confirmado",
    detail:
      "El ranking de esta convocatoria ya fue confirmado de manera definitiva y no admite modificaciones posteriores.",
  },
  RESULTADO_CONSOLIDADO_NO_ENCONTRADO: {
    title: "Resultado consolidado no encontrado",
    detail:
      "No se encontró un resultado consolidado registrado para la postulación seleccionada. Actualiza el listado e inténtalo nuevamente.",
  },
  DISCREPANCIA_NO_DETECTADA: {
    title: "Sin alerta de discrepancia activa",
    detail: "Este resultado consolidado no presenta una alerta de discrepancia pendiente de revisión.",
  },
  DISCREPANCIA_YA_REVISADA: {
    title: "Discrepancia ya revisada",
    detail: "La alerta de discrepancia de esta postulación ya fue revisada anteriormente.",
  },
  COMENTARIO_REVISION_REQUERIDO: {
    title: "Comentario de revisión inválido",
    detail: `El comentario de revisión de discrepancia es obligatorio y debe tener entre ${LONGITUD_MIN_COMENTARIO_DISCREPANCIA} y ${LONGITUD_MAX_COMENTARIO_DISCREPANCIA} caracteres.`,
  },
  CONSOLIDACION_INVALIDA: {
    title: "Datos de consolidación inválidos",
    detail: "Verifica la postulación o los filtros seleccionados e inténtalo nuevamente.",
  },
  CONFLICTO_INTERES_DECISOR: {
    title: "Impedimento por conflicto de interés",
    detail:
      "No puedes resolver este empate o caso límite porque presentas un conflicto de interés declarado sobre al menos una de las postulaciones involucradas.",
  },
  CASO_LIMITE_YA_RESUELTO: {
    title: "Caso límite ya resuelto",
    detail:
      "Este empate o caso límite ya cuenta con una decisión registrada e inmutable. Actualiza el ranking para ver el estado vigente.",
  },
  CASO_LIMITE_NO_DETECTADO: {
    title: "Sin caso límite activo por resolver",
    detail:
      "Actualmente no existe un empate en la línea de corte ni un caso límite presupuestario pendiente en esta convocatoria.",
  },
  SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD: {
    title: "Selección excede la disponibilidad",
    detail:
      "Las postulaciones seleccionadas superan los cupos efectivos o el presupuesto disponible para resolver este caso límite.",
  },
  SELECCION_CASO_LIMITE_INVALIDA: {
    title: "Selección de postulaciones inválida",
    detail:
      "Debes seleccionar al menos una postulación perteneciente al grupo afectado por el caso límite activo.",
  },
  DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD: {
    title: "La decisión de desempate excede la disponibilidad actual",
    detail:
      "La disponibilidad de cupos o presupuesto cambió después de resolver el caso límite y ya no alcanza para confirmar la selección previa.",
  },
  JUSTIFICACION_CASO_LIMITE_REQUERIDA: {
    title: "Justificación obligatoria",
    detail: `La justificación de la resolución debe tener entre ${LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE} y ${LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE} caracteres.`,
  },
  EMPATES_SIN_RESOLVER: {
    title: "Empates pendientes en la línea de corte",
    detail:
      "No es posible confirmar el ranking mientras existan empates o casos límite sin resolver en la línea de corte.",
  },
  DISCREPANCIAS_SIN_REVISAR_EN_CORTE: {
    title: "Discrepancias sin revisar en la línea de corte",
    detail:
      "Existen alertas de discrepancia sin revisar en o adyacentes a la línea de corte. Revísalas previamente o confirma expresamente que deseas continuar.",
  },
  PERIODO_REVISION_ABIERTO: {
    title: "Periodo de revisión aún abierto",
    detail:
      "Esta operación solo puede ejecutarse cuando haya cerrado formalmente el periodo de revisión de la convocatoria.",
  },
  PERIODO_REVISION_NO_INICIADO: {
    title: "Periodo de revisión no iniciado",
    detail: "El periodo de revisión de la convocatoria aún no ha iniciado.",
  },
  CONVOCATORIA_CANCELADA: {
    title: "Convocatoria cancelada",
    detail: "La convocatoria se encuentra cancelada y no permite continuar con el proceso de selección.",
  },
  CONVOCATORIA_NO_ENCONTRADA: {
    title: "Convocatoria no encontrada",
    detail: "No fue posible encontrar la convocatoria seleccionada. Verifica tu selección e inténtalo nuevamente.",
  },
  RANKING_SIN_RESULTADOS: {
    title: "Sin resultados consolidados",
    detail:
      "La convocatoria aún no tiene resultados consolidados suficientes para ejecutar esta operación.",
  },
  LISTA_ESPERA_SIN_CANDIDATOS: {
    title: "Sin candidatos disponibles en lista de espera",
    detail:
      "No existen candidatos pendientes disponibles en la lista de espera de esta convocatoria para completar la acción.",
  },
  ENTRADA_LISTA_ESPERA_NO_ENCONTRADA: {
    title: "Entrada de lista de espera no encontrada",
    detail:
      "No se encontró el registro solicitado en la lista de espera de esta convocatoria. Actualiza la vista.",
  },
  ENTRADA_LISTA_ESPERA_YA_ELEGIBLE: {
    title: "Candidato ya marcado como elegible",
    detail: "La entrada seleccionada ya fue marcada previamente como elegible por vacante.",
  },
  ENTRADA_LISTA_ESPERA_YA_PROMOVIDA: {
    title: "Entrada de lista de espera ya promovida",
    detail: "Esta postulación ya fue promovida anteriormente y habilitada para adjudicación.",
  },
  ORDEN_LISTA_ESPERA_VIOLADO: {
    title: "Orden de lista de espera no respetado",
    detail:
      "La promoción debe respetar estrictamente el orden de la lista de espera. Solo puede promoverse al siguiente candidato pendiente en orden.",
  },
  SIN_CUPO_DISPONIBLE_PROMOCION: {
    title: "Sin cupo disponible para promover",
    detail:
      "El programa y la convocatoria no cuentan actualmente con cupos efectivos disponibles para promover a este candidato.",
  },
  PRESUPUESTO_INSUFICIENTE_PROMOCION: {
    title: "Presupuesto insuficiente para promover",
    detail:
      "El presupuesto efectivo disponible del programa no alcanza para cubrir el monto estimado de beca de este candidato.",
  },
  MOTIVO_PROMOCION_INVALIDO: {
    title: "Motivo de promoción inválido",
    detail: `El motivo de promoción no puede superar los ${LONGITUD_MAX_MOTIVO_PROMOCION} caracteres.`,
  },
  LISTA_ESPERA_INVALIDA: {
    title: "Datos de lista de espera inválidos",
    detail: "Revisa los datos ingresados en el formulario e inténtalo nuevamente.",
  },
  DEPENDENCIA_NO_DISPONIBLE: {
    title: "Servicio temporalmente no disponible",
    detail:
      "No fue posible verificar la disponibilidad de cupos o presupuesto en este momento. Conserva tus datos e inténtalo nuevamente en unos segundos.",
  },
  CONFLICTO_CONCURRENCIA: {
    title: "Actualización simultánea detectada",
    detail:
      "Otro cambio se registró al mismo tiempo sobre esta convocatoria. Actualiza la pantalla e inténtalo nuevamente.",
  },
  PERMISO_DENEGADO: {
    title: "Sin permisos para esta acción",
    detail: "Tu cuenta no cuenta con permisos habilitados para ejecutar esta operación.",
  },
};

export function humanizarErrorRanking(
  error: unknown,
  codigosPorPostulacion?: ReadonlyMap<string, string>,
): unknown {
  if (!error) {
    return error;
  }

  if (error instanceof ApiProblemError) {
    const codigoNormalizado = error.codigo?.trim().toUpperCase();
    const mapeo = codigoNormalizado ? MENSAJES_ERROR_RANKING[codigoNormalizado] : undefined;

    if (mapeo) {
      return new ApiProblemError({
        status: error.status,
        title: mapeo.title,
        detail: mapeo.detail,
        codigo: error.codigo,
        type: error.type,
        instance: error.instance,
        errors: error.errors,
      });
    }

    if (error.status === 403) {
      return new ApiProblemError({
        status: error.status,
        title: "Sin permisos para esta acción",
        detail: "Tu cuenta no cuenta con permisos habilitados para completar esta operación.",
        codigo: error.codigo ?? "PERMISO_DENEGADO",
      });
    }

    if (error.status === 503 || error.status >= 500 || error.status === 0) {
      return new ApiProblemError({
        status: error.status,
        title: "Servicio temporalmente no disponible",
        detail:
          "No fue posible completar la operación en este momento. Conserva tus datos e inténtalo nuevamente en unos segundos.",
        codigo: error.codigo,
      });
    }

    return humanizarErrorServidor(error, codigosPorPostulacion ?? new Map());
  }

  return humanizarErrorServidor(error, codigosPorPostulacion ?? new Map());
}
