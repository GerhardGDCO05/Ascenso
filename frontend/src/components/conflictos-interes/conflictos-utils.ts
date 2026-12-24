import { etiquetaEstadoSeguimientoConflicto } from "@/components/evaluacion/etiquetas-dominio";
import type { BadgeVariant } from "@/components/ui/badge";
import type {
  ConflictoInteresDto,
  EstadoSeguimientoConflictoInteres,
  TipoDelegado,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";

export const LONGITUD_MINIMA_MOTIVO_CONFLICTO = 10;
export const LONGITUD_MAXIMA_MOTIVO_CONFLICTO = 1000;

export const ESTADOS_SEGUIMIENTO_CONFLICTO: readonly EstadoSeguimientoConflictoInteres[] = [
  "REEMPLAZO_PENDIENTE",
  "DELEGACION_PENDIENTE",
  "REEMPLAZADO",
  "DELEGADO",
];

export interface BadgeConflictoInfo {
  variant: BadgeVariant;
  label: string;
}

export function badgeEstadoSeguimientoConflicto(estado: string): BadgeConflictoInfo {
  const label = etiquetaEstadoSeguimientoConflicto(estado);
  switch (estado) {
    case "REEMPLAZO_PENDIENTE":
      return { variant: "warning", label };
    case "DELEGACION_PENDIENTE":
      return { variant: "warning", label };
    case "REEMPLAZADO":
      return { variant: "success", label };
    case "DELEGADO":
      return { variant: "success", label };
    default:
      return { variant: "neutral", label };
  }
}

export function etiquetaRolConflicto(rol: string): string {
  switch (rol) {
    case "EVALUADOR":
      return "Evaluador";
    case "COORDINADOR":
      return "Coordinación";
    default:
      return "Declarante";
  }
}

export function etiquetaTipoDelegado(tipo?: string | null): string {
  switch (tipo) {
    case "COORDINADOR":
      return "Coordinación alterna";
    case "DIRECCION":
      return "Dirección institucional";
    default:
      return "Sin asignar";
  }
}

export function validarMotivoConflicto(motivo: string): string | null {
  const limpio = motivo.trim();
  if (limpio.length === 0) {
    return "Ingresa el motivo justificado del conflicto de interés.";
  }
  if (
    limpio.length < LONGITUD_MINIMA_MOTIVO_CONFLICTO ||
    limpio.length > LONGITUD_MAXIMA_MOTIVO_CONFLICTO
  ) {
    return `El motivo justificado debe tener entre ${LONGITUD_MINIMA_MOTIVO_CONFLICTO} y ${LONGITUD_MAXIMA_MOTIVO_CONFLICTO} caracteres.`;
  }
  return null;
}

export function validarIdentificadorEntidad(valor: string, nombreCampo: string): string | null {
  const limpio = valor.trim();
  if (limpio.length === 0) {
    return `Ingresa el ${nombreCampo}.`;
  }
  if (!esGuidValido(limpio)) {
    return `El ${nombreCampo} ingresado no tiene un formato válido.`;
  }
  return null;
}

export function seleccionarConflictoPropio(
  conflictos: readonly ConflictoInteresDto[],
  usuarioActualId?: string | null,
): ConflictoInteresDto | null {
  if (conflictos.length === 0) {
    return null;
  }

  const usuarioNormalizado = usuarioActualId?.trim().toLowerCase();
  if (usuarioNormalizado) {
    const propio = conflictos.find(
      (item) => item.usuarioDeclaranteId.trim().toLowerCase() === usuarioNormalizado,
    );
    if (propio) {
      return propio;
    }
  }

  return conflictos[0] ?? null;
}

export function mapearTipoDelegadoACodigoRolPlt(tipoDelegado: TipoDelegado): string {
  return tipoDelegado === "DIRECCION" ? "DIRECCION" : "COORDINADOR_PROGRAMA";
}

export function sonIdentificadoresIguales(a?: string | null, b?: string | null): boolean {
  if (!a || !b) {
    return false;
  }
  return a.trim().toLowerCase() === b.trim().toLowerCase();
}

export function esAsignacionHabilitadaParaDeclararConflicto(estadoAsignacion?: string | null): boolean {
  return (
    estadoAsignacion === "PENDIENTE" ||
    estadoAsignacion === "EN_PROGRESO" ||
    estadoAsignacion === "COMPLETADA"
  );
}

interface MensajeErrorConflicto {
  title: string;
  detail: string;
}

const MENSAJES_ERROR_CONFLICTO: Record<string, MensajeErrorConflicto> = {
  ROL_DECLARANTE_NO_AUTORIZADO: {
    title: "Acción no autorizada para esta función",
    detail:
      "Tu cuenta no cuenta con los permisos habilitados para registrar un conflicto de interés desde esta función.",
  },
  ROL_DECLARANTE_REQUERIDO: {
    title: "Función declarante requerida",
    detail:
      "Es necesario especificar desde qué función se declara el conflicto de interés antes de continuar.",
  },
  EVALUADOR_SIN_ASIGNACION_VIGENTE: {
    title: "Sin asignación vigente sobre esta postulación",
    detail:
      "No cuentas con una asignación de evaluación vigente sobre esta postulación para registrar un conflicto.",
  },
  POSTULACION_SIN_CONTEXTO_EVALUACION: {
    title: "Postulación sin proceso de evaluación",
    detail:
      "La postulación indicada no cuenta actualmente con un proceso de evaluación registrado.",
  },
  CONFLICTO_INTERES_YA_DECLARADO: {
    title: "Conflicto de interés ya registrado",
    detail:
      "Ya declaraste previamente un conflicto de interés sobre esta postulación. El registro es definitivo e irreversible.",
  },
  CONSOLIDACION_CERRADA: {
    title: "Consolidación de ranking cerrada",
    detail:
      "No es posible declarar el conflicto porque la consolidación o decisión de ranking de esta postulación ya está cerrada.",
  },
  CONFLICTO_CONCURRENCIA: {
    title: "Conflicto de actualización simultánea",
    detail:
      "Se registró otro cambio al mismo tiempo sobre esta postulación. Actualiza la vista e inténtalo nuevamente.",
  },
  VALIDACION_FALLIDA: {
    title: "Revisa los datos ingresados",
    detail:
      "Uno o más campos obligatorios no cumplen el formato o la longitud permitida. Verifica el formulario e inténtalo nuevamente.",
  },
  CONFLICTO_INTERES_NO_ENCONTRADO: {
    title: "Conflicto de interés no encontrado",
    detail:
      "No se encontró el conflicto de interés seleccionado para esta postulación. Actualiza la bandeja para verificar su estado.",
  },
  DELEGACION_YA_ASIGNADA: {
    title: "Autoridad delegada ya asignada",
    detail:
      "Este conflicto de interés ya cuenta con una Autoridad Delegada registrada y no admite una nueva asignación.",
  },
  CONFLICTO_NO_REQUIERE_DELEGACION: {
    title: "Este conflicto no admite delegación",
    detail:
      "Este conflicto de interés se gestiona mediante reemplazo de evaluador y no requiere asignar una Autoridad Delegada.",
  },
  DELEGADO_INVALIDO: {
    title: "Persona seleccionada no elegible",
    detail:
      "La persona indicada no puede ser designada como Autoridad Delegada. Debe ser distinta de quien declaró el conflicto y no tener conflicto sobre esta postulación.",
  },
  CONFLICTO_INTERES_DECISOR: {
    title: "No puedes delegar sobre tu propio conflicto",
    detail:
      "Presentas un conflicto de interés declarado sobre esta postulación y no puedes designar una Autoridad Delegada para atenderlo.",
  },
  PERMISO_DENEGADO: {
    title: "Sin permisos para esta acción",
    detail:
      "Tu cuenta no cuenta con permisos habilitados para completar esta operación.",
  },
};

export function humanizarErrorConflictoInteres(error: unknown): unknown {
  if (!error) {
    return error;
  }

  if (error instanceof ApiProblemError) {
    const codigoNormalizado = error.codigo?.trim().toUpperCase();
    const mapeo = codigoNormalizado ? MENSAJES_ERROR_CONFLICTO[codigoNormalizado] : undefined;

    if (mapeo) {
      return new ApiProblemError({
        status: error.status,
        title: mapeo.title,
        detail: mapeo.detail,
        codigo: error.codigo,
        type: error.type,
        instance: error.instance,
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

    if (error.status === 400) {
      return new ApiProblemError({
        status: error.status,
        title: "Revisa los datos ingresados",
        detail:
          "Uno o más campos obligatorios no cumplen el formato o la longitud permitida. Verifica el formulario e inténtalo nuevamente.",
        codigo: error.codigo ?? "VALIDACION_FALLIDA",
      });
    }

    if (error.status >= 500 || error.status === 0) {
      return new ApiProblemError({
        status: error.status,
        title: "Servicio temporalmente no disponible",
        detail:
          "No fue posible completar la operación en este momento. Conserva tus datos e inténtalo nuevamente en unos segundos.",
        codigo: error.codigo,
      });
    }

    return new ApiProblemError({
      status: error.status,
      title: "No se pudo completar la operación",
      detail:
        "No fue posible procesar la solicitud. Verifica la información ingresada e inténtalo nuevamente.",
      codigo: error.codigo,
    });
  }

  if (error instanceof Error) {
    return new ApiProblemError({
      status: 0,
      title: "No se pudo completar la operación",
      detail: "Ocurrió un inconveniente inesperado. Inténtalo nuevamente.",
    });
  }

  return error;
}
