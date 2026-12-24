import {
  etiquetaEstadoAsignacion,
  etiquetaEstadoEvaluacion,
} from "@/components/evaluacion/etiquetas-dominio";
import type { BadgeVariant } from "@/components/ui/badge";
import type {
  CriterioEvaluacionDto,
  EstadoAsignacionEvaluacion,
  EstadoEvaluacion,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";

export const LONGITUD_MAXIMA_COMENTARIO_CRITERIO = 1000;
export const LONGITUD_MAXIMA_COMENTARIOS_GENERALES = 2000;
export const CLAVE_HISTORIAL_SUPERVISION = "ascenso.evaluaciones.supervision.historial.v1";
export const MAX_HISTORIAL_SUPERVISION = 8;

const REGEX_NUMERO_DOS_DECIMALES = /^\d+(?:\.\d{1,2})?$/;

export interface ObjetivoCalificacion {
  asignacionEvaluacionId: string;
  postulacionId: string;
  convocatoriaId: string;
  rubricaEvaluacionId: string | null;
  estadoAsignacion?: EstadoAsignacionEvaluacion | string;
  fechaLimiteEvaluacion?: string | null;
}

export interface BadgeEstadoInfo {
  variant: BadgeVariant;
  label: string;
}

export function badgeEstadoAsignacion(estado: string): BadgeEstadoInfo {
  const label = etiquetaEstadoAsignacion(estado);
  switch (estado) {
    case "PENDIENTE":
      return { variant: "warning", label };
    case "EN_PROGRESO":
      return { variant: "info", label };
    case "COMPLETADA":
      return { variant: "success", label };
    case "REASIGNADA_POR_CONFLICTO":
      return { variant: "danger", label };
    default:
      return { variant: "neutral", label };
  }
}

export function badgeEstadoEvaluacion(estado: string): BadgeEstadoInfo {
  const label = etiquetaEstadoEvaluacion(estado);
  switch (estado) {
    case "BORRADOR":
      return { variant: "warning", label };
    case "ENVIADA_DEFINITIVA":
      return { variant: "success", label };
    case "INVALIDADA_POR_CONFLICTO":
      return { variant: "danger", label };
    default:
      return { variant: "neutral", label };
  }
}

export function esEvaluacionSoloLectura(
  estadoEvaluacion?: EstadoEvaluacion | string | null,
  estadoAsignacion?: EstadoAsignacionEvaluacion | string | null,
): boolean {
  return (
    estadoEvaluacion === "ENVIADA_DEFINITIVA" ||
    estadoEvaluacion === "INVALIDADA_POR_CONFLICTO" ||
    estadoAsignacion === "REASIGNADA_POR_CONFLICTO"
  );
}

export interface ResultadoValidacionPuntaje {
  valido: boolean;
  vacio: boolean;
  valorNumerico: number | null;
  mensajeError: string | null;
}

export function validarPuntajeCriterio(
  valorTexto: string,
  criterio: Pick<CriterioEvaluacionDto, "puntajeMinimo" | "puntajeMaximo">,
): ResultadoValidacionPuntaje {
  const limpio = valorTexto.trim();
  if (limpio.length === 0) {
    return { valido: true, vacio: true, valorNumerico: null, mensajeError: null };
  }

  const normalizado = limpio.replace(",", ".");
  if (!REGEX_NUMERO_DOS_DECIMALES.test(normalizado)) {
    return {
      valido: false,
      vacio: false,
      valorNumerico: null,
      mensajeError: "Ingresa un número válido con un máximo de 2 decimales.",
    };
  }

  const numero = Number(normalizado);
  if (!Number.isFinite(numero)) {
    return {
      valido: false,
      vacio: false,
      valorNumerico: null,
      mensajeError: "El puntaje ingresado no es un número válido.",
    };
  }

  if (criterio.puntajeMaximo <= criterio.puntajeMinimo) {
    return {
      valido: false,
      vacio: false,
      valorNumerico: null,
      mensajeError: "La escala configurada para este criterio no es válida.",
    };
  }

  if (numero < criterio.puntajeMinimo || numero > criterio.puntajeMaximo) {
    return {
      valido: false,
      vacio: false,
      valorNumerico: null,
      mensajeError: `El puntaje debe estar entre ${formatearPuntaje(criterio.puntajeMinimo)} y ${formatearPuntaje(criterio.puntajeMaximo)}.`,
    };
  }

  return { valido: true, vacio: false, valorNumerico: numero, mensajeError: null };
}

export function validarComentarioCriterio(comentario: string): string | null {
  if (comentario.trim().length > LONGITUD_MAXIMA_COMENTARIO_CRITERIO) {
    return `El comentario del criterio no puede superar los ${LONGITUD_MAXIMA_COMENTARIO_CRITERIO} caracteres.`;
  }
  return null;
}

export function validarComentariosGenerales(comentarios: string): string | null {
  if (comentarios.trim().length > LONGITUD_MAXIMA_COMENTARIOS_GENERALES) {
    return `Los comentarios generales no pueden superar los ${LONGITUD_MAXIMA_COMENTARIOS_GENERALES} caracteres.`;
  }
  return null;
}

/**
 * Redondeo simétrico alejándose de cero (MidpointRounding.AwayFromZero de .NET)
 * replicando exactamente `ServicioCalculoPuntajeEvaluacion.cs`.
 */
export function redondearAwayFromZero(valor: number, decimales = 2): number {
  if (!Number.isFinite(valor)) {
    return 0;
  }

  const factor = 10 ** decimales;
  const signo = valor < 0 ? -1 : 1;
  const escalado = Math.abs(valor) * factor;
  const redondeado = Math.floor(escalado + 0.5 + 1e-12) / factor;
  return signo * redondeado;
}

export interface EntradaCalculoCriterio {
  criterio: Pick<CriterioEvaluacionDto, "puntajeMinimo" | "puntajeMaximo" | "pesoPorcentual">;
  puntajeAsignado: number | null;
}

export interface ResultadoCalculoEstimado {
  puntajeEstimado: number;
  criteriosCalificados: number;
  totalCriterios: number;
  completo: boolean;
}

/**
 * Calcula el puntaje total ponderado estimado en escala [0.00, 100.00]
 * replicando la fórmula de `ServicioCalculoPuntajeEvaluacion.cs` y protegiendo
 * el caso borde `puntajeMaximo <= puntajeMinimo`.
 */
export function calcularPuntajePonderadoEstimado(
  entradas: readonly EntradaCalculoCriterio[],
): ResultadoCalculoEstimado {
  let sumaPonderada = 0;
  let criteriosCalificados = 0;

  for (const { criterio, puntajeAsignado } of entradas) {
    if (puntajeAsignado === null || !Number.isFinite(puntajeAsignado)) {
      continue;
    }

    const amplitud = criterio.puntajeMaximo - criterio.puntajeMinimo;
    if (amplitud <= 0) {
      continue;
    }

    if (puntajeAsignado < criterio.puntajeMinimo || puntajeAsignado > criterio.puntajeMaximo) {
      continue;
    }

    const puntajeNormalizado = ((puntajeAsignado - criterio.puntajeMinimo) / amplitud) * 100;
    sumaPonderada += puntajeNormalizado * (criterio.pesoPorcentual / 100);
    criteriosCalificados += 1;
  }

  const totalCriterios = entradas.length;
  return {
    puntajeEstimado: redondearAwayFromZero(sumaPonderada, 2),
    criteriosCalificados,
    totalCriterios,
    completo: totalCriterios > 0 && criteriosCalificados === totalCriterios,
  };
}

export function formatearPuntaje(valor?: number | null): string {
  if (valor === null || valor === undefined || !Number.isFinite(valor)) {
    return "—";
  }
  return valor.toFixed(2);
}

export function esEvaluacionNoEncontrada(error: unknown): boolean {
  return (
    error instanceof ApiProblemError &&
    error.status === 404 &&
    (!error.codigo || error.codigo === "EVALUACION_NO_ENCONTRADA")
  );
}

export type EstadoConsultaCoevaluadores = "PERIODO_ABIERTO" | "CONFIDENCIAL" | "ERROR";

export function clasificarErrorCoevaluadores(error: unknown): EstadoConsultaCoevaluadores {
  if (error instanceof ApiProblemError) {
    if (error.status === 409 && error.codigo === "PERIODO_REVISION_ABIERTO") {
      return "PERIODO_ABIERTO";
    }
    if (error.status === 403 && error.codigo === "EVALUACION_CONFIDENCIAL") {
      return "CONFIDENCIAL";
    }
  }
  return "ERROR";
}

export interface HistorialSupervisionItem {
  postulacionId: string;
  consultadoEn: string;
  codigoPostulacion?: string;
}

export function leerHistorialSupervision(): HistorialSupervisionItem[] {
  if (typeof window === "undefined") {
    return [];
  }

  try {
    const crudo = window.localStorage.getItem(CLAVE_HISTORIAL_SUPERVISION);
    if (!crudo) {
      return [];
    }
    const parsed: unknown = JSON.parse(crudo);
    if (!Array.isArray(parsed)) {
      return [];
    }

    const validos: HistorialSupervisionItem[] = [];
    const vistos = new Set<string>();
    for (const item of parsed) {
      if (
        typeof item === "object" &&
        item !== null &&
        "postulacionId" in item &&
        "consultadoEn" in item &&
        typeof item.postulacionId === "string" &&
        typeof item.consultadoEn === "string" &&
        item.consultadoEn.trim().length > 0 &&
        esGuidValido(item.postulacionId)
      ) {
        const postulacionId = item.postulacionId.trim();
        const clave = postulacionId.toLowerCase();
        if (vistos.has(clave)) {
          continue;
        }
        vistos.add(clave);

        const codigoBruto =
          "codigoPostulacion" in item && typeof item.codigoPostulacion === "string"
            ? item.codigoPostulacion.trim()
            : "";

        validos.push(
          codigoBruto
            ? {
                postulacionId,
                consultadoEn: item.consultadoEn,
                codigoPostulacion: codigoBruto,
              }
            : {
                postulacionId,
                consultadoEn: item.consultadoEn,
              },
        );
      }
    }

    return validos.slice(0, MAX_HISTORIAL_SUPERVISION);
  } catch {
    return [];
  }
}

export function guardarPostulacionEnHistorialSupervision(
  postulacionId: string,
  codigoPostulacion?: string,
): HistorialSupervisionItem[] {
  const limpio = postulacionId.trim();
  if (!esGuidValido(limpio)) {
    return leerHistorialSupervision();
  }

  const previos = leerHistorialSupervision();
  const existente = previos.find(
    (item) => item.postulacionId.toLowerCase() === limpio.toLowerCase(),
  );
  const actuales = previos.filter(
    (item) => item.postulacionId.toLowerCase() !== limpio.toLowerCase(),
  );

  const codigoLimpio = codigoPostulacion?.trim() || existente?.codigoPostulacion?.trim() || "";
  const nuevo: HistorialSupervisionItem = codigoLimpio
    ? {
        postulacionId: limpio,
        consultadoEn: new Date().toISOString(),
        codigoPostulacion: codigoLimpio,
      }
    : {
        postulacionId: limpio,
        consultadoEn: new Date().toISOString(),
      };
  const actualizado = [nuevo, ...actuales].slice(0, MAX_HISTORIAL_SUPERVISION);

  if (typeof window !== "undefined") {
    try {
      window.localStorage.setItem(CLAVE_HISTORIAL_SUPERVISION, JSON.stringify(actualizado));
    } catch {
      // Ignorar errores de cuota o modo privado
    }
  }

  return actualizado;
}

export function limpiarHistorialSupervision(): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.removeItem(CLAVE_HISTORIAL_SUPERVISION);
  } catch {
    // Ignorar errores de almacenamiento local
  }
}
