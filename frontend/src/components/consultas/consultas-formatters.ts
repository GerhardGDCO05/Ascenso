import { referenciaRuta } from "@/lib/referencia-ruta";
import type {
  EstadoConsultaCodigo,
  TipoReferenciaConsultaCodigo,
} from "@/lib/api/ms-plt/types";

const ZONA_HORARIA_CARACAS = "America/Caracas";

export interface MetaEstadoConsulta {
  label: string;
  variant: "warning" | "info" | "neutral";
  descripcionCorta: string;
}

export function obtenerEstadoConsultaMeta(estado: EstadoConsultaCodigo): MetaEstadoConsulta {
  switch (estado) {
    case "ABIERTA":
      return {
        label: "Abierta",
        variant: "warning",
        descripcionCorta: "En espera de respuesta",
      };
    case "RESPONDIDA":
      return {
        label: "Respondida",
        variant: "info",
        descripcionCorta: "Respondida por el equipo",
      };
    case "CERRADA":
      return {
        label: "Cerrada",
        variant: "neutral",
        descripcionCorta: "Solo lectura",
      };
  }
}

export function obtenerTipoReferenciaLabel(tipo: TipoReferenciaConsultaCodigo): string {
  return tipo === "POSTULACION" ? "Postulación" : "Beca";
}

function obtenerClaveFechaCaracas(fecha: Date): string {
  return new Intl.DateTimeFormat("en-CA", {
    timeZone: ZONA_HORARIA_CARACAS,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(fecha);
}

export function formatearHoraCaracas(isoUtc: string): string {
  const fecha = new Date(isoUtc);
  if (Number.isNaN(fecha.getTime())) {
    return "";
  }
  return new Intl.DateTimeFormat("es-VE", {
    timeZone: ZONA_HORARIA_CARACAS,
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(fecha);
}

export function formatearFechaListaConsulta(isoUtc: string, ahora: Date = new Date()): string {
  const fecha = new Date(isoUtc);
  if (Number.isNaN(fecha.getTime())) {
    return "";
  }

  const claveHoy = obtenerClaveFechaCaracas(ahora);
  const ayer = new Date(ahora.getTime() - 24 * 60 * 60 * 1000);
  const claveAyer = obtenerClaveFechaCaracas(ayer);
  const claveFecha = obtenerClaveFechaCaracas(fecha);
  const hora = formatearHoraCaracas(isoUtc);

  if (claveFecha === claveHoy) {
    return `Hoy, ${hora}`;
  }
  if (claveFecha === claveAyer) {
    return `Ayer, ${hora}`;
  }

  const diaMes = new Intl.DateTimeFormat("es-VE", {
    timeZone: ZONA_HORARIA_CARACAS,
    day: "2-digit",
    month: "short",
  })
    .format(fecha)
    .replace(".", "");

  return `${diaMes}, ${hora}`;
}

export function formatearFechaHoraMensaje(isoUtc: string, ahora: Date = new Date()): string {
  const fecha = new Date(isoUtc);
  if (Number.isNaN(fecha.getTime())) {
    return "";
  }

  const claveHoy = obtenerClaveFechaCaracas(ahora);
  const claveFecha = obtenerClaveFechaCaracas(fecha);
  const hora = formatearHoraCaracas(isoUtc);

  if (claveFecha === claveHoy) {
    return hora;
  }

  const diaMes = new Intl.DateTimeFormat("es-VE", {
    timeZone: ZONA_HORARIA_CARACAS,
    day: "2-digit",
    month: "short",
  })
    .format(fecha)
    .replace(".", "");

  return `${diaMes}, ${hora}`;
}

export function formatearEtiquetaRolRemitente(rolRemitente: string): string {
  const normalizado = rolRemitente.trim().toUpperCase();
  switch (normalizado) {
    case "POSTULANTE":
      return "Postulante";
    case "BECARIO":
      return "Becario";
    case "COORDINADOR_PROGRAMA":
      return "Coordinador de Programa";
    case "ANALISTA_BECAS":
      return "Analista de Becas";
    case "GESTOR_BECAS":
      return "Gestor de Becas";
    case "DIRECCION":
      return "Dirección";
    case "COMITE_EVALUADOR":
      return "Comité Evaluador";
    case "ADMINISTRADOR_PLATAFORMA":
      return "Administración de Plataforma";
    default:
      return "Equipo de la Fundación";
  }
}

export function esRolSolicitante(rolRemitente: string): boolean {
  const normalizado = rolRemitente.trim().toUpperCase();
  return normalizado === "POSTULANTE" || normalizado === "BECARIO";
}

export function construirRutaExpediente(
  tipo: TipoReferenciaConsultaCodigo,
  referenciaId: string,
  modoEquipo: boolean,
): string {
  const ruta = referenciaRuta(referenciaId);
  if (tipo === "BECA") {
    return modoEquipo ? `/becas/otorgadas?becaId=${ruta}` : `/mis-becas?becaId=${ruta}`;
  }
  return modoEquipo ? `/postulaciones/${ruta}` : `/mis-postulaciones/${ruta}`;
}
