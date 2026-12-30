import { referenciaRuta } from "@/lib/referencia-ruta";
import type { BadgeVariant } from "@/components/ui/badge";
import type {
  PanelIndicadoresDireccionDto,
  PresupuestoIndicadorMonedaDto,
} from "@/lib/api/ms-aud/types";
import { ApiProblemError } from "@/lib/api/problem-details";
import type { EstadoConexionIndicadores } from "@/lib/realtime/indicadores-hub";

export interface FiltrosIndicadoresEstado {
  periodoAcademicoId: string;
  programaBecaId: string;
  moneda: string;
}

export interface SegmentosPresupuestoSvg {
  anchoEjecutado: number;
  anchoComprometido: number;
  anchoDisponible: number;
  tieneComprometido: boolean;
  tieneMovimientos: boolean;
}

export interface MetaEstadoConexion {
  label: string;
  variant: BadgeVariant;
  descripcion: string;
}

const UUID_REGEX = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const MONEDA_ISO_REGEX = /^[A-Z]{3}$/;

const FORMATO_ENTERO_ES_VE = new Intl.NumberFormat("es-VE", {
  maximumFractionDigits: 0,
});

const FORMATO_DECIMAL_ES_VE = new Intl.NumberFormat("es-VE", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const FORMATO_FECHA_HORA_CARACAS = new Intl.DateTimeFormat("es-VE", {
  timeZone: "America/Caracas",
  day: "2-digit",
  month: "short",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
});

export function formatearEntero(valor: number): string {
  if (!Number.isFinite(valor)) {
    return "0";
  }
  return FORMATO_ENTERO_ES_VE.format(Math.trunc(valor));
}

export function formatearMonto(valor: number): string {
  if (!Number.isFinite(valor)) {
    return "0,00";
  }
  return FORMATO_DECIMAL_ES_VE.format(valor);
}

export function formatearMontoConMoneda(valor: number, moneda: string): string {
  const codigo = moneda.trim().toUpperCase();
  return codigo ? `${formatearMonto(valor)} ${codigo}` : formatearMonto(valor);
}

export function formatearPorcentaje(valor: number): string {
  const seguro = Number.isFinite(valor) ? Math.max(0, Math.min(100, valor)) : 0;
  return `${FORMATO_DECIMAL_ES_VE.format(seguro)} %`;
}

export function formatearFechaHoraCaracas(fechaIso?: string | null): string {
  if (!fechaIso) {
    return "Sin actualizaciones registradas";
  }

  const fecha = new Date(fechaIso);
  if (Number.isNaN(fecha.getTime())) {
    return "Sin actualizaciones registradas";
  }

  return FORMATO_FECHA_HORA_CARACAS.format(fecha);
}

export function esErrorSegundoFactorRequerido(error: unknown): boolean {
  return (
    error instanceof ApiProblemError &&
    error.status === 401 &&
    error.codigo?.trim().toUpperCase() === "SEGUNDO_FACTOR_REQUERIDO"
  );
}

export function esErrorAccesoRestringido(error: unknown): boolean {
  return error instanceof ApiProblemError && error.status === 403;
}

export function calcularSegmentosPresupuestoSvg(
  presupuesto: PresupuestoIndicadorMonedaDto,
  anchoTotal = 1000,
): SegmentosPresupuestoSvg {
  const ejecutado = Number.isFinite(presupuesto.presupuestoEjecutado)
    ? Math.max(0, presupuesto.presupuestoEjecutado)
    : 0;
  const comprometido = Number.isFinite(presupuesto.presupuestoComprometido)
    ? Math.max(0, presupuesto.presupuestoComprometido)
    : 0;
  const disponible = Number.isFinite(presupuesto.presupuestoDisponible)
    ? Math.max(0, presupuesto.presupuestoDisponible)
    : 0;
  const gestionado = Number.isFinite(presupuesto.presupuestoGestionado)
    ? Math.max(0, presupuesto.presupuestoGestionado)
    : 0;

  const sumaSegmentos = ejecutado + comprometido + disponible;
  const base = Math.max(gestionado, sumaSegmentos);

  if (base <= 0 || anchoTotal <= 0) {
    return {
      anchoEjecutado: 0,
      anchoComprometido: 0,
      anchoDisponible: 0,
      tieneComprometido: comprometido > 0,
      tieneMovimientos: false,
    };
  }

  const anchoEjecutado = Math.min(anchoTotal, Math.round((ejecutado / base) * anchoTotal));
  const restanteTrasEjecutado = Math.max(0, anchoTotal - anchoEjecutado);
  const anchoComprometido =
    comprometido > 0
      ? Math.min(restanteTrasEjecutado, Math.round((comprometido / base) * anchoTotal))
      : 0;
  const restanteTrasComprometido = Math.max(0, restanteTrasEjecutado - anchoComprometido);
  const anchoDisponible =
    disponible > 0
      ? Math.min(restanteTrasComprometido, Math.round((disponible / base) * anchoTotal))
      : 0;

  return {
    anchoEjecutado,
    anchoComprometido,
    anchoDisponible,
    tieneComprometido: comprometido > 0,
    tieneMovimientos: sumaSegmentos > 0,
  };
}

export function sanearIdFiltroInicial(valor?: string | null): string {
  const limpio = valor?.trim() ?? "";
  return UUID_REGEX.test(limpio) ? limpio : "";
}

export function sanearMonedaInicial(valor?: string | null): string {
  const limpia = valor?.trim().toUpperCase() ?? "";
  return MONEDA_ISO_REGEX.test(limpia) ? limpia : "";
}

export function construirUrlIndicadores(filtros: FiltrosIndicadoresEstado): string {
  const params = new URLSearchParams();
  if (filtros.periodoAcademicoId) {
    params.set("periodoAcademicoId", referenciaRuta(filtros.periodoAcademicoId));
  }
  if (filtros.programaBecaId) {
    params.set("programaBecaId", referenciaRuta(filtros.programaBecaId));
  }
  if (filtros.moneda) {
    params.set("moneda", filtros.moneda);
  }
  const qs = params.toString();
  return qs ? `/indicadores?${qs}` : "/indicadores";
}

export function tieneFiltrosActivos(filtros: FiltrosIndicadoresEstado): boolean {
  return Boolean(filtros.periodoAcademicoId || filtros.programaBecaId || filtros.moneda);
}

export function construirEtiquetasRespaldo(
  ids: readonly string[],
  mapaCatalogo: ReadonlyMap<string, string>,
  prefijo: string,
): Map<string, string> {
  const respaldo = new Map<string, string>();
  let contador = 1;

  for (const id of ids) {
    const clave = id.trim().toLowerCase();
    if (!clave || mapaCatalogo.has(clave) || respaldo.has(clave)) {
      continue;
    }
    respaldo.set(clave, `${prefijo} #${contador}`);
    contador += 1;
  }

  return respaldo;
}

export function resolverNombreEtiqueta(
  id: string,
  mapaCatalogo: ReadonlyMap<string, string>,
  mapaRespaldo: ReadonlyMap<string, string>,
  defecto: string,
): string {
  const clave = id.trim().toLowerCase();
  return mapaCatalogo.get(clave) ?? mapaRespaldo.get(clave) ?? defecto;
}

export function obtenerMonedasCombinadas(
  actuales: readonly string[],
  panel: PanelIndicadoresDireccionDto | null,
  monedaActiva: string,
): string[] {
  const conjunto = new Set<string>();

  for (const moneda of actuales) {
    const limpia = sanearMonedaInicial(moneda);
    if (limpia) {
      conjunto.add(limpia);
    }
  }

  const activaLimpia = sanearMonedaInicial(monedaActiva);
  if (activaLimpia) {
    conjunto.add(activaLimpia);
  }

  if (panel) {
    for (const total of panel.resumenGlobal.totalesFinancierosPorMoneda) {
      const limpia = sanearMonedaInicial(total.moneda);
      if (limpia) {
        conjunto.add(limpia);
      }
    }
    for (const item of panel.indicadores) {
      for (const presupuesto of item.presupuestosPorMoneda) {
        const limpia = sanearMonedaInicial(presupuesto.moneda);
        if (limpia) {
          conjunto.add(limpia);
        }
      }
    }
  }

  return Array.from(conjunto).sort((a, b) => a.localeCompare(b));
}

export function obtenerMetaEstadoConexion(estado: EstadoConexionIndicadores): MetaEstadoConexion {
  switch (estado) {
    case "en_vivo":
      return {
        label: "En vivo",
        variant: "success",
        descripcion: "Sincronización automática instantánea activa",
      };
    case "conectando":
    case "reconectando":
      return {
        label: "Reconectando...",
        variant: "warning",
        descripcion: "Restableciendo sincronización en vivo",
      };
    case "respaldo":
    default:
      return {
        label: "Actualización periódica",
        variant: "neutral",
        descripcion: "Actualización automática cada 30 segundos",
      };
  }
}
