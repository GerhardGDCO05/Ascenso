import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export const CLAVE_HISTORIAL_RUBRICAS = "ascenso.rubricas.historial.v1";
export const CLAVE_HISTORIAL_COMITES = "ascenso.comites.historial.v1";
export const MAX_HISTORIAL_LOCAL = 12;

export interface EntradaHistorialLocal {
  id: string;
  nombre: string;
  programaNombre: string;
  convocatoriaNombre: string;
  fecha: string;
}

export interface NuevaEntradaHistorialLocal {
  id: string;
  nombre: string;
  programaNombre?: string;
  convocatoriaNombre?: string;
  fecha?: string;
}

function leerHistorialPorClave(clave: string): EntradaHistorialLocal[] {
  if (typeof window === "undefined") {
    return [];
  }

  try {
    const crudo = window.localStorage.getItem(clave);
    if (!crudo) {
      return [];
    }

    const parsed: unknown = JSON.parse(crudo);
    if (!Array.isArray(parsed)) {
      return [];
    }

    const validos: EntradaHistorialLocal[] = [];
    const vistos = new Set<string>();

    for (const item of parsed) {
      if (typeof item !== "object" || item === null) {
        continue;
      }

      const registro = item as Record<string, unknown>;
      const id = typeof registro.id === "string" ? registro.id.trim() : "";
      const nombre = typeof registro.nombre === "string" ? registro.nombre.trim() : "";
      const programaNombre =
        typeof registro.programaNombre === "string" ? registro.programaNombre.trim() : "";
      const convocatoriaNombre =
        typeof registro.convocatoriaNombre === "string" ? registro.convocatoriaNombre.trim() : "";
      const fecha = typeof registro.fecha === "string" ? registro.fecha.trim() : "";

      if (!esGuidValido(id) || nombre.length === 0 || fecha.length === 0) {
        continue;
      }

      const idNormalizado = id.toLowerCase();
      if (vistos.has(idNormalizado)) {
        continue;
      }
      vistos.add(idNormalizado);

      validos.push({
        id,
        nombre,
        programaNombre,
        convocatoriaNombre,
        fecha,
      });
    }

    return validos.slice(0, MAX_HISTORIAL_LOCAL);
  } catch {
    return [];
  }
}

function persistirHistorialPorClave(clave: string, entradas: readonly EntradaHistorialLocal[]): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.setItem(clave, JSON.stringify(entradas));
  } catch {
    // Ignorar errores de cuota o almacenamiento bloqueado
  }
}

function guardarEnHistorialPorClave(
  clave: string,
  entrada: NuevaEntradaHistorialLocal,
): EntradaHistorialLocal[] {
  const id = entrada.id.trim();
  const nombre = entrada.nombre.trim();
  const actuales = leerHistorialPorClave(clave);

  if (!esGuidValido(id) || nombre.length === 0) {
    return actuales;
  }

  const idNormalizado = id.toLowerCase();
  const previo = actuales.find((item) => item.id.toLowerCase() === idNormalizado);
  const restantes = actuales.filter((item) => item.id.toLowerCase() !== idNormalizado);

  const nueva: EntradaHistorialLocal = {
    id,
    nombre,
    programaNombre: entrada.programaNombre?.trim() || previo?.programaNombre || "",
    convocatoriaNombre: entrada.convocatoriaNombre?.trim() || previo?.convocatoriaNombre || "",
    fecha: entrada.fecha?.trim() || new Date().toISOString(),
  };

  const actualizado = [nueva, ...restantes].slice(0, MAX_HISTORIAL_LOCAL);
  persistirHistorialPorClave(clave, actualizado);
  return actualizado;
}

function eliminarDeHistorialPorClave(clave: string, id: string): EntradaHistorialLocal[] {
  const idNormalizado = id.trim().toLowerCase();
  const actuales = leerHistorialPorClave(clave);
  if (!idNormalizado) {
    return actuales;
  }

  const actualizado = actuales.filter((item) => item.id.toLowerCase() !== idNormalizado);
  persistirHistorialPorClave(clave, actualizado);
  return actualizado;
}

function limpiarHistorialPorClave(clave: string): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.removeItem(clave);
  } catch {
    // Ignorar errores de almacenamiento bloqueado
  }
}

export function leerHistorialRubricas(): EntradaHistorialLocal[] {
  return leerHistorialPorClave(CLAVE_HISTORIAL_RUBRICAS);
}

export function guardarRubricaEnHistorial(
  entrada: NuevaEntradaHistorialLocal,
): EntradaHistorialLocal[] {
  return guardarEnHistorialPorClave(CLAVE_HISTORIAL_RUBRICAS, entrada);
}

export function eliminarRubricaDeHistorial(id: string): EntradaHistorialLocal[] {
  return eliminarDeHistorialPorClave(CLAVE_HISTORIAL_RUBRICAS, id);
}

export function limpiarHistorialRubricas(): void {
  limpiarHistorialPorClave(CLAVE_HISTORIAL_RUBRICAS);
}

export function leerHistorialComites(): EntradaHistorialLocal[] {
  return leerHistorialPorClave(CLAVE_HISTORIAL_COMITES);
}

export function guardarComiteEnHistorial(
  entrada: NuevaEntradaHistorialLocal,
): EntradaHistorialLocal[] {
  return guardarEnHistorialPorClave(CLAVE_HISTORIAL_COMITES, entrada);
}

export function eliminarComiteDeHistorial(id: string): EntradaHistorialLocal[] {
  return eliminarDeHistorialPorClave(CLAVE_HISTORIAL_COMITES, id);
}

export function limpiarHistorialComites(): void {
  limpiarHistorialPorClave(CLAVE_HISTORIAL_COMITES);
}
