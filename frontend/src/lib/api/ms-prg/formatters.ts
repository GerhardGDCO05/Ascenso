const FORMATO_USD = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const REGEX_GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function formatearMonedaUsd(monto: number): string {
  const valor = Number.isFinite(monto) ? monto : 0;
  return FORMATO_USD.format(valor);
}

export function formatearPorcentaje(parte: number, total: number): string {
  if (!Number.isFinite(parte) || !Number.isFinite(total) || total <= 0) {
    return "0.0%";
  }

  return `${((parte / total) * 100).toFixed(1)}%`;
}

export function formatearFecha(iso?: string | null): string {
  if (!iso) return "—";
  const soloFecha = iso.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  if (soloFecha) {
    const [, anio, mes, dia] = soloFecha;
    return `${dia}/${mes}/${anio}`;
  }

  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }

  return new Intl.DateTimeFormat("es-VE", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  }).format(fecha);
}

export function formatearFechaHora(iso?: string | null): string {
  if (!iso) return "—";
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }

  return new Intl.DateTimeFormat("es-VE", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  }).format(fecha);
}

export function truncarGuid(guid?: string | null): string {
  if (!guid) return "—";
  if (guid.length <= 13) return guid;
  return `${guid.slice(0, 8)}...${guid.slice(-4)}`;
}

export function esGuidValido(valor: string): boolean {
  return REGEX_GUID.test(valor.trim());
}

export function obtenerDiasRestantes(fechaFinIso?: string | null): number | null {
  if (!fechaFinIso) return null;
  const fin = new Date(`${fechaFinIso.slice(0, 10)}T23:59:59`);
  if (Number.isNaN(fin.getTime())) return null;

  const diffMs = fin.getTime() - Date.now();
  return Math.ceil(diffMs / (1000 * 60 * 60 * 24));
}
