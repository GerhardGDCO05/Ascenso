import { obtenerDiasRestantes } from "@/lib/api/ms-prg/formatters";

export {
  esGuidValido,
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
  formatearPorcentaje,
  obtenerDiasRestantes,
  truncarGuid,
} from "@/lib/api/ms-prg/formatters";

/**
 * Evalúa si una oferta venció con precisión de hora/minuto cuando recibe un
 * timestamp ISO (`DateTimeOffset`), o por fin del día si solo incluye fecha.
 */
export function estaOfertaVencida(fechaIso?: string | null): boolean {
  if (!fechaIso) return false;
  if (fechaIso.includes("T")) {
    const ms = new Date(fechaIso).getTime();
    return !Number.isNaN(ms) && ms <= Date.now();
  }
  return (obtenerDiasRestantes(fechaIso) ?? 0) < 0;
}
