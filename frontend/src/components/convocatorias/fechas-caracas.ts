const ZONA_CARACAS = "America/Caracas";

const FORMATEADOR_ISO_CARACAS = new Intl.DateTimeFormat("en-CA", {
  timeZone: ZONA_CARACAS,
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

const FORMATEADOR_CORTO_CARACAS = new Intl.DateTimeFormat("es-ES", {
  timeZone: ZONA_CARACAS,
  day: "2-digit",
  month: "short",
  year: "numeric",
});

/**
 * Extrae la fecha calendario `YYYY-MM-DD` en zona horaria `America/Caracas`
 * a partir de una cadena ISO UTC o `YYYY-MM-DD` sin desfase `+1 día`.
 */
export function aSoloFechaCaracas(valor: string): string {
  const limpio = valor.trim();
  if (/^\d{4}-\d{2}-\d{2}$/.test(limpio)) {
    return limpio;
  }
  const fecha = new Date(limpio);
  if (Number.isNaN(fecha.getTime())) {
    return limpio.slice(0, 10);
  }
  return FORMATEADOR_ISO_CARACAS.format(fecha);
}

/**
 * Formatea una fecha ISO UTC o `YYYY-MM-DD` para visualización humana en `America/Caracas`.
 */
export function formatearFechaCortaCaracas(valor: string): string {
  const limpio = valor.trim();
  if (/^\d{4}-\d{2}-\d{2}$/.test(limpio)) {
    const [anioStr = "", mesStr = "", diaStr = ""] = limpio.split("-");
    const anio = Number.parseInt(anioStr, 10);
    const mes = Number.parseInt(mesStr, 10);
    const dia = Number.parseInt(diaStr, 10);
    if (!Number.isFinite(anio) || !Number.isFinite(mes) || !Number.isFinite(dia)) {
      return limpio;
    }
    const fechaUtc = new Date(Date.UTC(anio, mes - 1, dia, 12, 0, 0));
    return FORMATEADOR_CORTO_CARACAS.format(fechaUtc);
  }
  const fecha = new Date(limpio);
  if (Number.isNaN(fecha.getTime())) {
    return limpio.slice(0, 10);
  }
  return FORMATEADOR_CORTO_CARACAS.format(fecha);
}

/**
 * Devuelve la fecha calendario actual en `America/Caracas` en formato `YYYY-MM-DD`.
 */
export function hoyCaracasIso(): string {
  return FORMATEADOR_ISO_CARACAS.format(new Date());
}

/**
 * Suma o resta días calendario a una fecha `YYYY-MM-DD` sin artefactos de huso horario.
 */
export function sumarDiasIso(fechaIso: string, dias: number): string {
  const [anioStr = "", mesStr = "", diaStr = ""] = fechaIso.split("-");
  const anio = Number.parseInt(anioStr, 10);
  const mes = Number.parseInt(mesStr, 10);
  const dia = Number.parseInt(diaStr, 10);
  if (!Number.isFinite(anio) || !Number.isFinite(mes) || !Number.isFinite(dia)) {
    return fechaIso;
  }
  const fecha = new Date(Date.UTC(anio, mes - 1, dia + dias, 12, 0, 0));
  return FORMATEADOR_ISO_CARACAS.format(fecha);
}
