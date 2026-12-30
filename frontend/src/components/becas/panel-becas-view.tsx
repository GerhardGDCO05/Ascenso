"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  ArrowRight,
  BarChart3,
  BellRing,
  ChevronRight,
  ClipboardCheck,
  GraduationCap,
  History,
  Info,
  Mail,
  Plus,
  RefreshCw,
  ShieldCheck,
  Wallet,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import {
  AvisoRolBeca,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
} from "@/components/becas/campos-beca";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import { consultarDesembolsos } from "@/lib/api/ms-becas/desembolsos.service";
import {
  estaOfertaVencida,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { consultarOfertas } from "@/lib/api/ms-becas/ofertas.service";
import { consultarPausas } from "@/lib/api/ms-becas/pausas.service";
import { consultarRenovaciones } from "@/lib/api/ms-becas/renovaciones.service";
import { consultarReportesAcademicos } from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  BecaResumenDto,
  DesembolsoListadoDto,
  OfertaResumenDto,
  PausaResumenDto,
  RenovacionResumenDto,
  ReporteAcademicoResumenDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import {
  ApiProblemError,
  humanizarErrorServidor,
} from "@/lib/api/problem-details";

const TAMANO_CONSULTA_MS_BEC = 50;
const MS_POR_HORA = 60 * 60 * 1000;
const MS_POR_48_HORAS = 48 * MS_POR_HORA;
const MAX_ALERTAS_VISIBLES = 6;
const MAX_REPORTES_RECIENTES = 3;

type CategoriaAlerta = "TODOS" | "OFERTAS_FIRMAS" | "DESEMBOLSOS" | "TRAMITES";

interface AlertaPrioritariaItem {
  id: string;
  categoria: Exclude<CategoriaAlerta, "TODOS">;
  prioridad: number;
  etiqueta: string;
  variante: BadgeVariant;
  titulo: string;
  detalle: string;
  accionTexto: string;
  href: string;
}

const FILTROS_ALERTA: ReadonlyArray<{ value: CategoriaAlerta; label: string }> = [
  { value: "TODOS", label: "Todos" },
  { value: "OFERTAS_FIRMAS", label: "Ofertas y firmas" },
  { value: "DESEMBOLSOS", label: "Desembolsos" },
  { value: "TRAMITES", label: "Trámites" },
];

function esErrorProhibido(error: unknown): boolean {
  return error instanceof ApiProblemError && error.status === 403;
}

function textoVencimientoOferta(fechaIso: string): {
  etiqueta: string;
  variante: BadgeVariant;
  prioridad: number;
} {
  const ahora = Date.now();
  const venceMs = new Date(fechaIso).getTime();
  if (Number.isNaN(venceMs)) {
    return { etiqueta: "Oferta pendiente", variante: "warning", prioridad: 3 };
  }
  const diffMs = venceMs - ahora;
  const diffHoras = Math.max(1, Math.ceil(diffMs / MS_POR_HORA));
  if (diffMs <= MS_POR_48_HORAS) {
    const etiqueta =
      diffHoras <= 24
        ? `Vence en ${diffHoras} h`
        : `Vence en ${Math.ceil(diffHoras / 24)} días`;
    return { etiqueta, variante: "danger", prioridad: 1 };
  }
  const dias = Math.ceil(diffHoras / 24);
  return {
    etiqueta: `Vence en ${dias} días`,
    variante: "warning",
    prioridad: 4,
  };
}

function formatearPromedio(valor: number): string {
  return Number.isFinite(valor) ? valor.toFixed(2) : "—";
}

function etiquetaTipoPausa(tipo: string): string {
  return tipo.toUpperCase() === "APLAZAMIENTO" ? "Aplazamiento" : "Pausa";
}

function barraProgresoClase(clave: "activas" | "otorgadas" | "pausadas" | "cerradas"): string {
  switch (clave) {
    case "activas":
      return "bg-[#15803D]";
    case "otorgadas":
      return "bg-[#D97706]";
    case "pausadas":
      return "bg-[#2563EB]";
    case "cerradas":
      return "bg-[#94A3B8]";
  }
}

export function PanelBecasView() {
  const router = useRouter();
  const {
    cargandoSesion,
    esAdminBeca,
    esAdminFinanciero,
    esAuditor,
    esCoordinador,
    esDireccion,
    esEnlaceUniversidad,
    esUsuarioExternoPortal,
    puedeAccederPanelBecas,
  } = usePermisosBeca();

  const soloEnlaceUniversidad =
    esEnlaceUniversidad && !esAdminBeca && !esAdminFinanciero && !esAuditor;
  const soloAuditor = esAuditor && !esAdminBeca && !esAdminFinanciero;
  const puedeVerDesembolsos = esDireccion || esAdminFinanciero || esCoordinador;

  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [mapaProgramas, setMapaProgramas] = useState<Record<string, string>>({});
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [catalogosCargados, setCatalogosCargados] = useState(false);

  const [becas, setBecas] = useState<BecaResumenDto[]>([]);
  const [totalBecasSrv, setTotalBecasSrv] = useState<number | null>(null);
  const [ofertas, setOfertas] = useState<OfertaResumenDto[]>([]);
  const [desembolsos, setDesembolsos] = useState<DesembolsoListadoDto[]>([]);
  const [renovaciones, setRenovaciones] = useState<RenovacionResumenDto[]>([]);
  const [pausas, setPausas] = useState<PausaResumenDto[]>([]);
  const [reportes, setReportes] = useState<ReporteAcademicoResumenDto[]>([]);

  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [sinAlcanceProgramas, setSinAlcanceProgramas] = useState(false);
  const [filtroAlerta, setFiltroAlerta] = useState<CategoriaAlerta>("TODOS");

  useEffect(() => {
    if (cargandoSesion) return;
    if (esUsuarioExternoPortal) {
      router.replace("/mis-becas");
      return;
    }
    if (soloEnlaceUniversidad) {
      router.replace("/becas/reportes");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, soloEnlaceUniversidad, router]);

  useEffect(() => {
    let cancelado = false;

    async function cargarCatalogos() {
      const [perRes, progRes] = await Promise.allSettled([
        listarPeriodosAcademicos(),
        consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      ]);

      if (cancelado) return;

      const listaPeriodos =
        perRes.status === "fulfilled" ? (perRes.value ?? []) : [];
      setPeriodos(listaPeriodos);

      const periodoActual = listaPeriodos.find((p) => p.esActual)?.id ?? "";
      setPeriodoFiltro((prev) => prev || periodoActual);

      if (progRes.status === "fulfilled") {
        const mapa: Record<string, string> = {};
        for (const programa of progRes.value.items ?? []) {
          mapa[programa.id] = programa.nombre;
        }
        setMapaProgramas(mapa);
      }

      setCatalogosCargados(true);
    }

    void cargarCatalogos();
    return () => {
      cancelado = true;
    };
  }, []);

  const cargarPanel = useCallback(async () => {
    if (
      !catalogosCargados ||
      cargandoSesion ||
      esUsuarioExternoPortal ||
      soloEnlaceUniversidad ||
      !puedeAccederPanelBecas
    ) {
      return;
    }

    if (soloAuditor) {
      setBecas([]);
      setTotalBecasSrv(null);
      setOfertas([]);
      setDesembolsos([]);
      setRenovaciones([]);
      setPausas([]);
      setReportes([]);
      setErrorCarga(null);
      setSinAlcanceProgramas(false);
      setCargando(false);
      return;
    }

    setCargando(true);
    setErrorCarga(null);
    setSinAlcanceProgramas(false);

    const periodoAcademicoId = periodoFiltro || undefined;
    const tareas: Array<{
      clave:
        | "becas"
        | "ofertas"
        | "desembolsos"
        | "renovaciones"
        | "pausas"
        | "reportes";
      promesa: Promise<unknown>;
    }> = [];

    if (esAdminBeca) {
      tareas.push(
        {
          clave: "becas",
          promesa: consultarBecas({
            pagina: 1,
            tamanoPagina: TAMANO_CONSULTA_MS_BEC,
            periodoAcademicoId,
          }),
        },
        {
          clave: "ofertas",
          promesa: consultarOfertas({
            pagina: 1,
            tamanoPagina: TAMANO_CONSULTA_MS_BEC,
            periodoAcademicoId,
          }),
        },
        {
          clave: "renovaciones",
          promesa: consultarRenovaciones({
            pagina: 1,
            tamanoPagina: TAMANO_CONSULTA_MS_BEC,
            periodoAcademicoId,
          }),
        },
        {
          clave: "pausas",
          promesa: consultarPausas({
            pagina: 1,
            tamanoPagina: TAMANO_CONSULTA_MS_BEC,
          }),
        },
        {
          clave: "reportes",
          promesa: consultarReportesAcademicos({
            pagina: 1,
            tamanoPagina: TAMANO_CONSULTA_MS_BEC,
            periodoAcademicoId,
          }),
        },
      );
    }

    if (puedeVerDesembolsos) {
      tareas.push({
        clave: "desembolsos",
        promesa: consultarDesembolsos({
          pagina: 1,
          tamanoPagina: TAMANO_CONSULTA_MS_BEC,
          periodoAcademicoId,
        }),
      });
    }

    if (tareas.length === 0) {
      setCargando(false);
      return;
    }

    const resultados = await Promise.allSettled(tareas.map((t) => t.promesa));

    let exitos = 0;
    const errores: unknown[] = [];

    let nuevasBecas: BecaResumenDto[] = [];
    let nuevoTotalBecas: number | null = null;
    let nuevasOfertas: OfertaResumenDto[] = [];
    let nuevosDesembolsos: DesembolsoListadoDto[] = [];
    let nuevasRenovaciones: RenovacionResumenDto[] = [];
    let nuevasPausas: PausaResumenDto[] = [];
    let nuevosReportes: ReporteAcademicoResumenDto[] = [];

    resultados.forEach((res, idx) => {
      const clave = tareas[idx]!.clave;
      if (res.status === "fulfilled") {
        exitos += 1;
        switch (clave) {
          case "becas": {
            const page = res.value as { items?: BecaResumenDto[]; totalRegistros?: number };
            nuevasBecas = page.items ?? [];
            nuevoTotalBecas =
              typeof page.totalRegistros === "number"
                ? page.totalRegistros
                : nuevasBecas.length;
            break;
          }
          case "ofertas": {
            const page = res.value as { items?: OfertaResumenDto[] };
            nuevasOfertas = page.items ?? [];
            break;
          }
          case "desembolsos": {
            const page = res.value as { items?: DesembolsoListadoDto[] };
            nuevosDesembolsos = page.items ?? [];
            break;
          }
          case "renovaciones": {
            const page = res.value as { items?: RenovacionResumenDto[] };
            nuevasRenovaciones = page.items ?? [];
            break;
          }
          case "pausas": {
            const page = res.value as { items?: PausaResumenDto[] };
            nuevasPausas = page.items ?? [];
            break;
          }
          case "reportes": {
            const page = res.value as { items?: ReporteAcademicoResumenDto[] };
            nuevosReportes = page.items ?? [];
            break;
          }
        }
      } else {
        errores.push(res.reason);
      }
    });

    setBecas(nuevasBecas);
    setTotalBecasSrv(nuevoTotalBecas);
    setOfertas(nuevasOfertas);
    setDesembolsos(nuevosDesembolsos);
    setRenovaciones(nuevasRenovaciones);
    setPausas(nuevasPausas);
    setReportes(nuevosReportes);

    if (exitos === 0 && errores.length > 0) {
      if (errores.every(esErrorProhibido)) {
        setSinAlcanceProgramas(true);
      } else {
        setErrorCarga(errores[0]);
      }
    }

    setCargando(false);
  }, [
    catalogosCargados,
    cargandoSesion,
    esAdminBeca,
    esUsuarioExternoPortal,
    periodoFiltro,
    puedeAccederPanelBecas,
    puedeVerDesembolsos,
    soloAuditor,
    soloEnlaceUniversidad,
  ]);

  useEffect(() => {
    void cargarPanel();
  }, [cargarPanel]);

  const resolverNombrePrograma = useCallback(
    (nombrePrograma: string | null | undefined, programaBecaId: string) =>
      textoVisible(nombrePrograma) || textoVisible(mapaProgramas[programaBecaId], "Programa de beca"),
    [mapaProgramas],
  );

  const metricas = useMemo(() => {
    const becasActivas = becas.filter((b) => b.estado === "ACTIVA").length;
    const becasOtorgadas = becas.filter((b) => b.estado === "OTORGADA").length;
    const becasSuspendidas = becas.filter((b) => b.estado === "SUSPENDIDA").length;
    const becasCerradas = becas.filter(
      (b) =>
        b.estado === "CONCLUIDA" ||
        b.estado === "RENOVADA" ||
        b.estado === "REVOCADA",
    ).length;
    const totalBecas = totalBecasSrv ?? becas.length;
    const compromisosEnRevision = becas.filter(
      (b) => b.estadoCompromiso === "EN_REVISION",
    ).length;

    const ahoraMs = Date.now();
    const ofertasPendientesVigentes = ofertas.filter(
      (o) =>
        o.estado === "PENDIENTE_RESPUESTA" &&
        !estaOfertaVencida(o.fechaVencimientoAceptacion),
    );
    const ofertasPorVencer48h = ofertasPendientesVigentes.filter((o) => {
      const ms = new Date(o.fechaVencimientoAceptacion).getTime();
      return !Number.isNaN(ms) && ms > ahoraMs && ms - ahoraMs <= MS_POR_48_HORAS;
    }).length;

    const desembolsosConfirmados = desembolsos.filter(
      (d) => d.estado === "PAGADO_CONFIRMADO",
    );
    const montoEjecutadoTotal = desembolsosConfirmados.reduce(
      (acc, d) => acc + Number(d.montoEjecutado ?? d.montoProgramado ?? 0),
      0,
    );
    const montoProgramadoValido = desembolsos
      .filter((d) => d.estado !== "CANCELADO" && d.estado !== "SUSPENDIDO")
      .reduce((acc, d) => acc + Number(d.montoProgramado ?? 0), 0);
    const porcentajeEjecutado =
      montoProgramadoValido > 0
        ? Math.min(100, Math.round((montoEjecutadoTotal / montoProgramadoValido) * 100))
        : 0;
    const desembolsosPorConfirmar = desembolsos.filter(
      (d) => d.estado === "EN_PROCESO",
    ).length;
    const desembolsosConIncidencia = desembolsos.filter(
      (d) =>
        d.estado === "FALLIDO" ||
        d.estado === "DEVUELTO" ||
        Boolean(d.incidenciaAbiertaId),
    ).length;
    const montoPorDesembolsar = desembolsos
      .filter(
        (d) =>
          d.estado === "PROGRAMADO" ||
          d.estado === "EN_PROCESO" ||
          d.estado === "FALLIDO" ||
          d.estado === "DEVUELTO",
      )
      .reduce((acc, d) => acc + Number(d.montoProgramado ?? 0), 0);

    const renovacionesEnRevision = renovaciones.filter(
      (r) => r.estado === "SOLICITADA_EN_CURSO",
    ).length;
    const pausasEnRevision = pausas.filter(
      (p) => p.estado === "SOLICITADA" || p.estado === "EN_REVISION",
    ).length;
    const tramitesPorRevisar =
      renovacionesEnRevision + pausasEnRevision + compromisosEnRevision;

    const reportesCumplen = reportes.filter(
      (r) => r.evaluacion?.cumpleCondiciones === true,
    ).length;
    const reportesPorEvaluar = reportes.filter((r) => r.evaluacion === null).length;
    const reportesEnRiesgo = reportes.filter(
      (r) => r.evaluacion?.cumpleCondiciones === false,
    ).length;

    const reportesRecientes = [...reportes]
      .sort(
        (a, b) =>
          new Date(b.fechaEntrega).getTime() - new Date(a.fechaEntrega).getTime(),
      )
      .slice(0, MAX_REPORTES_RECIENTES);

    return {
      becasActivas,
      becasOtorgadas,
      becasSuspendidas,
      becasCerradas,
      totalBecas,
      compromisosEnRevision,
      ofertasPendientes: ofertasPendientesVigentes.length,
      ofertasPorVencer48h,
      ofertasPendientesVigentes,
      montoEjecutadoTotal,
      porcentajeEjecutado,
      desembolsosPorConfirmar,
      desembolsosConIncidencia,
      montoPorDesembolsar,
      renovacionesEnRevision,
      pausasEnRevision,
      tramitesPorRevisar,
      reportesCumplen,
      reportesPorEvaluar,
      reportesEnRiesgo,
      reportesRecientes,
    };
  }, [becas, desembolsos, ofertas, pausas, renovaciones, reportes, totalBecasSrv]);

  const alertasPrioritarias = useMemo<AlertaPrioritariaItem[]>(() => {
    const lista: AlertaPrioritariaItem[] = [];

    for (const oferta of metricas.ofertasPendientesVigentes) {
      const vencimiento = textoVencimientoOferta(oferta.fechaVencimientoAceptacion);
      const programa = resolverNombrePrograma(
        oferta.nombrePrograma,
        oferta.programaBecaId,
      );
      lista.push({
        id: `oferta-${oferta.ofertaId}`,
        categoria: "OFERTAS_FIRMAS",
        prioridad: vencimiento.prioridad,
        etiqueta: vencimiento.etiqueta,
        variante: vencimiento.variante,
        titulo: [codigoVisible(oferta.codigoBeca), programa].filter(Boolean).join(" · "),
        detalle: `Oferta enviada · Cédula ${oferta.numeroDocumentoEstudiante} · Sin respuesta`,
        accionTexto: "Revisar oferta",
        href: "/becas/ofertas",
      });
    }

    for (const beca of becas) {
      if (beca.estadoCompromiso !== "EN_REVISION") continue;
      const programa = resolverNombrePrograma(
        beca.nombrePrograma,
        beca.programaBecaId,
      );
      lista.push({
        id: `compromiso-${beca.becaId}`,
        categoria: "OFERTAS_FIRMAS",
        prioridad: 2,
        etiqueta: "Compromiso",
        variante: "warning",
        titulo: [codigoVisible(beca.codigoBeca), programa].filter(Boolean).join(" · "),
        detalle: `Compromiso PDF cargado · Cédula ${beca.numeroDocumentoEstudiante} · Pendiente de validación`,
        accionTexto: "Validar firma",
        href: "/becas/otorgadas",
      });
    }

    for (const desembolso of desembolsos) {
      const tieneIncidencia =
        desembolso.estado === "FALLIDO" ||
        desembolso.estado === "DEVUELTO" ||
        Boolean(desembolso.incidenciaAbiertaId);

      if (tieneIncidencia) {
        lista.push({
          id: `desembolso-inc-${desembolso.id}`,
          categoria: "DESEMBOLSOS",
          prioridad: 1,
          etiqueta: "Incidencia bancaria",
          variante: "danger",
          titulo: `${codigoVisible(desembolso.codigoBeca) || "Desembolso"} · Cuota ${desembolso.numeroCuota} de ${desembolso.totalCuotasCalendario}`,
          detalle: `${formatearMonedaUsd(desembolso.montoProgramado)} · Cédula ${desembolso.numeroDocumentoEstudiante} · Atención bancaria pendiente`,
          accionTexto: "Resolver incidencia",
          href: "/becas/desembolsos",
        });
      } else if (desembolso.estado === "EN_PROCESO") {
        lista.push({
          id: `desembolso-conf-${desembolso.id}`,
          categoria: "DESEMBOLSOS",
          prioridad: 3,
          etiqueta: "Por confirmar",
          variante: "info",
          titulo: `${codigoVisible(desembolso.codigoBeca) || "Desembolso"} · Cuota ${desembolso.numeroCuota} de ${desembolso.totalCuotasCalendario}`,
          detalle: `${formatearMonedaUsd(desembolso.montoEjecutado ?? desembolso.montoProgramado)} · Cédula ${desembolso.numeroDocumentoEstudiante} · Pendiente de confirmación`,
          accionTexto: "Confirmar pago",
          href: "/becas/desembolsos",
        });
      }
    }

    for (const renovacion of renovaciones) {
      if (renovacion.estado !== "SOLICITADA_EN_CURSO") continue;
      const programa = resolverNombrePrograma(
        renovacion.nombrePrograma,
        renovacion.programaBecaId,
      );
      lista.push({
        id: `renovacion-${renovacion.id}`,
        categoria: "TRAMITES",
        prioridad: 4,
        etiqueta: "Renovación",
        variante: "primary",
        titulo: [codigoVisible(renovacion.codigoBeca), programa].filter(Boolean).join(" · "),
        detalle: `Solicitud en revisión · Cédula ${renovacion.numeroDocumentoEstudiante} · ${formatearMonedaUsd(renovacion.montoSolicitado)}`,
        accionTexto: "Evaluar",
        href: "/becas/renovaciones",
      });
    }

    for (const pausa of pausas) {
      if (pausa.estado !== "SOLICITADA" && pausa.estado !== "EN_REVISION") continue;
      const programa = resolverNombrePrograma(
        pausa.nombrePrograma,
        pausa.programaBecaId,
      );
      lista.push({
        id: `pausa-${pausa.pausaId}`,
        categoria: "TRAMITES",
        prioridad: 5,
        etiqueta: `${etiquetaTipoPausa(pausa.tipoPausa)} solicitada`,
        variante: "info",
        titulo: [codigoVisible(pausa.codigoBeca), programa].filter(Boolean).join(" · "),
        detalle: `${textoVisible(pausa.motivo, "—")} · Cédula ${pausa.numeroDocumentoEstudiante}`,
        accionTexto: "Gestionar pausa",
        href: "/becas/pausas",
      });
    }

    return lista.sort((a, b) => a.prioridad - b.prioridad);
  }, [
    becas,
    desembolsos,
    metricas.ofertasPendientesVigentes,
    pausas,
    renovaciones,
    resolverNombrePrograma,
  ]);

  const alertasFiltradas = useMemo(() => {
    const base =
      filtroAlerta === "TODOS"
        ? alertasPrioritarias
        : alertasPrioritarias.filter((item) => item.categoria === filtroAlerta);
    return base;
  }, [alertasPrioritarias, filtroAlerta]);

  const carteraBarras = useMemo(() => {
    const base = metricas.totalBecas > 0 ? metricas.totalBecas : 1;
    const calcular = (cantidad: number) =>
      metricas.totalBecas > 0 ? Math.round((cantidad / base) * 100) : 0;

    return [
      {
        clave: "activas" as const,
        etiqueta: "Activas",
        cantidad: metricas.becasActivas,
        porcentaje: calcular(metricas.becasActivas),
      },
      {
        clave: "otorgadas" as const,
        etiqueta: "Otorgadas por activar",
        cantidad: metricas.becasOtorgadas,
        porcentaje: calcular(metricas.becasOtorgadas),
      },
      {
        clave: "pausadas" as const,
        etiqueta: "En pausa o suspendidas",
        cantidad: metricas.becasSuspendidas,
        porcentaje: calcular(metricas.becasSuspendidas),
      },
      {
        clave: "cerradas" as const,
        etiqueta: "Concluidas, renovadas o revocadas",
        cantidad: metricas.becasCerradas,
        porcentaje: calcular(metricas.becasCerradas),
      },
    ];
  }, [
    metricas.becasActivas,
    metricas.becasCerradas,
    metricas.becasOtorgadas,
    metricas.becasSuspendidas,
    metricas.totalBecas,
  ]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>(Object.entries(mapaProgramas));
    for (const periodo of periodos) {
      mapa.set(periodo.id, `Periodo ${periodo.codigo}`);
    }
    return mapa;
  }, [mapaProgramas, periodos]);

  const errorHumanizado = useMemo(
    () => (errorCarga ? humanizarErrorServidor(errorCarga, mapaNombresErrores) : null),
    [errorCarga, mapaNombresErrores],
  );

  const accesosRapidos = useMemo(() => {
    const ofertasSub = esAdminBeca
      ? metricas.ofertasPendientes === 1
        ? "1 oferta pendiente de respuesta"
        : `${metricas.ofertasPendientes} ofertas pendientes de respuesta`
      : "Consulta y seguimiento de ofertas";

    const otorgadasSub = esAdminBeca
      ? metricas.compromisosEnRevision === 1
        ? "1 compromiso por revisar"
        : `${metricas.compromisosEnRevision} compromisos por revisar`
      : "Consulta de becas vigentes";

    const desembolsosSub = puedeVerDesembolsos
      ? `${metricas.desembolsosPorConfirmar} por confirmar · ${metricas.desembolsosConIncidencia} incidencias`
      : "Solo disponible para perfiles autorizados";

    const totalRenPausas = metricas.renovacionesEnRevision + metricas.pausasEnRevision;
    const tramitesSub = esAdminBeca
      ? totalRenPausas === 1
        ? "1 solicitud en revisión"
        : `${totalRenPausas} solicitudes en revisión`
      : "Seguimiento de renovaciones y pausas";

    return [
      {
        href: "/becas/otorgamiento",
        titulo: "Otorgamiento y Ofertas",
        subtitulo: ofertasSub,
        icono: ClipboardCheck,
        fondo: "bg-[#FFF7ED] text-[#EA580C]",
        visible: esAdminBeca,
      },
      {
        href: "/becas/otorgadas",
        titulo: "Becas otorgadas",
        subtitulo: otorgadasSub,
        icono: GraduationCap,
        fondo: "bg-[#FFFBEB] text-[#D97706]",
        visible: esAdminBeca,
      },
      {
        href: "/becas/desembolsos",
        titulo: "Desembolsos",
        subtitulo: desembolsosSub,
        icono: Wallet,
        fondo: "bg-[#EFF6FF] text-[#2563EB]",
        visible: puedeVerDesembolsos,
      },
      {
        href: "/becas/renovaciones",
        titulo: "Renovaciones y Pausas",
        subtitulo: tramitesSub,
        icono: RefreshCw,
        fondo: "bg-[#FFF7ED] text-[#EA580C]",
        visible: esAdminBeca,
      },
      {
        href: "/becas/historial",
        titulo: "Historial de becarios",
        subtitulo: "Trayectorias y cadenas de renovación",
        icono: History,
        fondo: "bg-[#F1F5F9] text-[#475569]",
        visible: true,
      },
      {
        href: "/becas/reportes",
        titulo: "Seguimiento y Reportes",
        subtitulo: "Constancias académicas y resumen institucional",
        icono: BarChart3,
        fondo: "bg-[#DCFCE7] text-[#15803D]",
        visible: true,
      },
    ].filter((item) => item.visible);
  }, [esAdminBeca, metricas, puedeVerDesembolsos]);

  if (!cargandoSesion && !puedeAccederPanelBecas) {
    return (
      <div className="mx-auto max-w-2xl py-8">
        <AvisoRolBeca mensaje="No cuentas con permisos para acceder al Panel de Becas administrativo." />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <BecasSubnav />

      {/* Encabezado */}
      <section className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Panel de Becas
          </h1>
          <p className="mt-1 max-w-2xl text-sm text-[#64748B]">
            Resumen operativo del ciclo actual, alertas prioritarias y acceso rápido
            a cada flujo de gestión.
          </p>
        </div>

        {!soloAuditor && (
          <div className="flex flex-wrap items-center gap-2.5">
            <select
              aria-label="Filtrar por periodo académico"
              value={periodoFiltro}
              onChange={(event) => setPeriodoFiltro(event.target.value)}
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] shadow-xs focus:border-[#F97316] focus:outline-none sm:text-sm"
            >
              <option value="">Todos los periodos</option>
              {periodos.map((periodo) => (
                <option key={periodo.id} value={periodo.id}>
                  Periodo {periodo.codigo}
                  {periodo.esActual ? " (Actual)" : ""}
                </option>
              ))}
            </select>

            <button
              type="button"
              onClick={() => void cargarPanel()}
              disabled={cargando}
              className={CLASE_BOTON_SECUNDARIO}
            >
              <RefreshCw
                className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`}
              />
              Actualizar
            </button>

            {esAdminBeca && (
              <Link
                href="/becas/otorgamiento"
                className={`${CLASE_BOTON_PRIMARIO} h-9 px-3.5 text-xs sm:text-sm`}
              >
                <Plus className="h-4 w-4" />
                Otorgar beca
              </Link>
            )}
          </div>
        )}
      </section>

      {soloAuditor && (
        <section className="rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] p-5">
          <div className="flex items-start gap-3">
            <ShieldCheck className="mt-0.5 h-5 w-5 shrink-0 text-[#1D4ED8]" />
            <div>
              <h2 className="text-sm font-semibold text-[#1E3A8A]">
                Acceso de consulta y auditoría
              </h2>
              <p className="mt-1 text-xs leading-5 text-[#1E40AF]">
                Tu perfil cuenta con acceso de lectura al historial longitudinal de
                becarios y a los reportes institucionales. Utiliza los accesos
                rápidos inferiores para iniciar tu revisión.
              </p>
            </div>
          </div>
        </section>
      )}

      {Boolean(errorHumanizado) && (
        <ProblemAlert
          error={errorHumanizado}
          onDismiss={() => setErrorCarga(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {sinAlcanceProgramas && !errorHumanizado && (
        <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <EmptyState
            icon={<Info className="h-5 w-5" />}
            title="Tu cuenta no tiene programas asignados"
            description="Para consultar el resumen operativo de becas necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
          />
        </section>
      )}

      {!sinAlcanceProgramas && !errorHumanizado && !soloAuditor && (
        <>
          {/* Fila de 4 tarjetas KPI */}
          <section
            aria-label="Indicadores del periodo"
            className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4"
          >
            {/* KPI 1: Becas activas */}
            <article className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-medium text-[#64748B]">
                  Becas activas
                </span>
                <Badge variant="success">En curso</Badge>
              </div>
              {cargando ? (
                <div className="mt-4 space-y-2">
                  <Skeleton className="h-8 w-20" />
                  <Skeleton className="h-3.5 w-40" />
                </div>
              ) : esAdminBeca ? (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    {metricas.becasActivas}
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    De {metricas.totalBecas}{" "}
                    {metricas.totalBecas === 1 ? "beca" : "becas"} en el periodo ·{" "}
                    {metricas.becasOtorgadas} por activar
                  </p>
                </>
              ) : (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    —
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    Disponible para Dirección y Coordinación
                  </p>
                </>
              )}
            </article>

            {/* KPI 2: Ofertas pendientes */}
            <article className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-medium text-[#64748B]">
                  Ofertas pendientes
                </span>
                <Badge
                  variant={
                    esAdminBeca && metricas.ofertasPendientes > 0
                      ? "warning"
                      : "neutral"
                  }
                >
                  {esAdminBeca && metricas.ofertasPendientes > 0
                    ? "Atención"
                    : "Al día"}
                </Badge>
              </div>
              {cargando ? (
                <div className="mt-4 space-y-2">
                  <Skeleton className="h-8 w-16" />
                  <Skeleton className="h-3.5 w-36" />
                </div>
              ) : esAdminBeca ? (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    {metricas.ofertasPendientes}
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    {metricas.ofertasPorVencer48h > 0
                      ? `${metricas.ofertasPorVencer48h} ${metricas.ofertasPorVencer48h === 1 ? "vence" : "vencen"} en menos de 48 h`
                      : metricas.ofertasPendientes > 0
                        ? "Postulantes con respuesta pendiente"
                        : "Sin ofertas pendientes"}
                  </p>
                </>
              ) : (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    —
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    Disponible para Dirección y Coordinación
                  </p>
                </>
              )}
            </article>

            {/* KPI 3: Desembolsos del periodo */}
            <article className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-medium text-[#64748B]">
                  Desembolsos del periodo
                </span>
                <Badge variant="info">
                  {puedeVerDesembolsos
                    ? `${metricas.porcentajeEjecutado}% ejecutado`
                    : "Restringido"}
                </Badge>
              </div>
              {cargando ? (
                <div className="mt-4 space-y-2">
                  <Skeleton className="h-8 w-36" />
                  <Skeleton className="h-3.5 w-44" />
                </div>
              ) : puedeVerDesembolsos ? (
                <>
                  <p className="mt-3 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
                    {formatearMonedaUsd(metricas.montoEjecutadoTotal)}
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    {metricas.desembolsosPorConfirmar} pendientes de confirmación ·{" "}
                    {metricas.desembolsosConIncidencia} con incidencia
                  </p>
                </>
              ) : (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    —
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    Solo disponible para perfiles financieros
                  </p>
                </>
              )}
            </article>

            {/* KPI 4: Trámites por revisar */}
            <article className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-medium text-[#64748B]">
                  Trámites por revisar
                </span>
                <Badge
                  variant={
                    esAdminBeca && metricas.tramitesPorRevisar > 0
                      ? "primary"
                      : "neutral"
                  }
                >
                  {esAdminBeca && metricas.tramitesPorRevisar > 0
                    ? "En cola"
                    : "Al día"}
                </Badge>
              </div>
              {cargando ? (
                <div className="mt-4 space-y-2">
                  <Skeleton className="h-8 w-16" />
                  <Skeleton className="h-3.5 w-44" />
                </div>
              ) : esAdminBeca ? (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    {metricas.tramitesPorRevisar}
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    {metricas.renovacionesEnRevision} renovaciones ·{" "}
                    {metricas.pausasEnRevision} pausas ·{" "}
                    {metricas.compromisosEnRevision} compromisos
                  </p>
                </>
              ) : (
                <>
                  <p className="mt-3 font-display text-3xl font-bold tracking-tight text-[#0F172A]">
                    —
                  </p>
                  <p className="mt-2 text-xs text-[#64748B]">
                    Disponible para Dirección y Coordinación
                  </p>
                </>
              )}
            </article>
          </section>

          {/* Sección principal en 2 columnas */}
          <section className="grid gap-6 lg:grid-cols-[minmax(0,1.65fr)_minmax(300px,1fr)]">
            {/* Izquierda: Atención prioritaria */}
            <article className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
              <div className="flex flex-col justify-between gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center">
                <div className="flex items-center gap-2.5">
                  <BellRing className="h-4 w-4 text-[#EA580C]" />
                  <h2 className="font-display text-base font-semibold text-[#0F172A]">
                    Atención prioritaria
                  </h2>
                  <Badge variant="neutral">
                    {alertasFiltradas.length}{" "}
                    {alertasFiltradas.length === 1 ? "pendiente" : "pendientes"}
                  </Badge>
                </div>

                <div className="flex flex-wrap items-center gap-1.5">
                  {FILTROS_ALERTA.map((filtro) => {
                    const activo = filtroAlerta === filtro.value;
                    return (
                      <button
                        key={filtro.value}
                        type="button"
                        onClick={() => setFiltroAlerta(filtro.value)}
                        className={`rounded-full border px-3 py-1 text-xs font-medium transition-colors ${
                          activo
                            ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                            : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                        }`}
                      >
                        {filtro.label}
                      </button>
                    );
                  })}
                </div>
              </div>

              <div className="divide-y divide-[#F1F5F9]">
                {cargando ? (
                  <div className="space-y-3 p-5">
                    <Skeleton className="h-12 w-full" />
                    <Skeleton className="h-12 w-full" />
                    <Skeleton className="h-12 w-full" />
                  </div>
                ) : alertasFiltradas.length === 0 ? (
                  <div className="p-6">
                    <EmptyState
                      icon={<Mail className="h-5 w-5" />}
                      title="No hay alertas prioritarias en esta categoría"
                      description="Cuando existan ofertas por vencer, compromisos por revisar, incidencias de pago o solicitudes en cola aparecerán aquí."
                    />
                  </div>
                ) : (
                  alertasFiltradas
                    .slice(0, MAX_ALERTAS_VISIBLES)
                    .map((alerta) => (
                      <div
                        key={alerta.id}
                        className="flex flex-col justify-between gap-3 px-5 py-3.5 transition-colors hover:bg-[#F8FAFC]/70 sm:flex-row sm:items-center"
                      >
                        <div className="flex min-w-0 flex-col gap-2 sm:flex-row sm:items-center sm:gap-3.5">
                          <Badge
                            variant={alerta.variante}
                            className="w-fit shrink-0"
                          >
                            {alerta.etiqueta}
                          </Badge>
                          <div className="min-w-0">
                            <p className="truncate text-sm font-semibold text-[#0F172A]">
                              {alerta.titulo}
                            </p>
                            <p className="truncate text-xs text-[#64748B]">
                              {alerta.detalle}
                            </p>
                          </div>
                        </div>

                        <Link
                          href={alerta.href}
                          className={`${CLASE_BOTON_SECUNDARIO} shrink-0 self-start sm:self-center`}
                        >
                          {alerta.accionTexto}
                          <ArrowRight className="h-3.5 w-3.5" />
                        </Link>
                      </div>
                    ))
                )}
              </div>
            </article>

            {/* Derecha: Estado de la cartera */}
            <article className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div>
                <div className="flex items-center justify-between gap-2">
                  <h2 className="font-display text-base font-semibold text-[#0F172A]">
                    Estado de la cartera
                  </h2>
                  <span className="text-xs font-medium text-[#64748B]">
                    {cargando || !esAdminBeca
                      ? "—"
                      : `${metricas.totalBecas} ${metricas.totalBecas === 1 ? "beca" : "becas"}`}
                  </span>
                </div>

                {cargando ? (
                  <div className="mt-5 space-y-4">
                    <Skeleton className="h-6 w-full" />
                    <Skeleton className="h-6 w-full" />
                    <Skeleton className="h-6 w-full" />
                    <Skeleton className="h-6 w-full" />
                  </div>
                ) : !esAdminBeca ? (
                  <div className="mt-5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs leading-5 text-[#64748B]">
                    El desglose de estados de cartera está disponible para Dirección y
                    Coordinación de Programa.
                  </div>
                ) : (
                  <div className="mt-5 space-y-4">
                    {carteraBarras.map((barra) => (
                      <div key={barra.clave}>
                        <div className="mb-1.5 flex items-center justify-between gap-2 text-xs">
                          <span className="font-medium text-[#0F172A]">
                            {barra.etiqueta}
                          </span>
                          <span className="text-[#64748B]">
                            {barra.cantidad} ({barra.porcentaje}%)
                          </span>
                        </div>
                        <div className="h-2 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
                          <div
                            style={{ width: `${barra.porcentaje}%` }}
                            className={`h-full rounded-full transition-all duration-300 ${barraProgresoClase(barra.clave)}`}
                          />
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <div className="mt-6 flex items-end justify-between gap-3 border-t border-[#E2E8F0] pt-4">
                <div>
                  <p className="text-xs text-[#64748B]">
                    Por desembolsar en el periodo
                  </p>
                  <p className="mt-0.5 font-display text-lg font-bold text-[#0F172A]">
                    {cargando || !puedeVerDesembolsos
                      ? "—"
                      : formatearMonedaUsd(metricas.montoPorDesembolsar)}
                  </p>
                </div>

                {esAdminBeca && (
                  <Link
                    href="/becas/otorgadas"
                    className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:text-[#C2410C]"
                  >
                    Ver cartera
                    <ArrowRight className="h-3.5 w-3.5" />
                  </Link>
                )}
              </div>
            </article>
          </section>
        </>
      )}

      {/* Sección inferior en 2 columnas */}
      {!sinAlcanceProgramas && (
        <section className="grid gap-6 lg:grid-cols-[minmax(0,1.45fr)_minmax(300px,1fr)]">
          {/* Izquierda: Accesos rápidos del módulo */}
          <article className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex items-center justify-between gap-2">
              <h2 className="font-display text-base font-semibold text-[#0F172A]">
                Accesos rápidos del módulo
              </h2>
              <span className="text-xs font-medium text-[#64748B]">
                Flujos principales
              </span>
            </div>

            <div className="mt-4 grid gap-3 sm:grid-cols-2">
              {accesosRapidos.map(
                ({ href, titulo, subtitulo, icono: Icon, fondo }) => (
                  <Link
                    key={href}
                    href={href}
                    className="group flex items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC]/70 p-3.5 transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED]"
                  >
                    <div className="flex min-w-0 items-center gap-3">
                      <span
                        className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${fondo}`}
                      >
                        <Icon className="h-4.5 w-4.5" />
                      </span>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold text-[#0F172A]">
                          {titulo}
                        </p>
                        <p className="truncate text-xs text-[#64748B]">
                          {subtitulo}
                        </p>
                      </div>
                    </div>
                    <ChevronRight className="h-4 w-4 shrink-0 text-[#94A3B8] transition-transform group-hover:translate-x-0.5 group-hover:text-[#EA580C]" />
                  </Link>
                ),
              )}
            </div>
          </article>

          {/* Derecha: Seguimiento académico del periodo */}
          <article className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex items-center justify-between gap-2">
              <h2 className="font-display text-base font-semibold text-[#0F172A]">
                Seguimiento académico del periodo
              </h2>
              <Link
                href="/becas/reportes"
                className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-[#EA580C] hover:text-[#C2410C]"
              >
                Ir a reportes
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            </div>

            {soloAuditor || !esAdminBeca ? (
              <div className="mt-4 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs leading-5 text-[#64748B]">
                Consulta los reportes académicos y el consolidado institucional desde
                el módulo de seguimiento y reportes.
              </div>
            ) : cargando ? (
              <div className="mt-4 space-y-3">
                <div className="grid grid-cols-3 gap-2.5">
                  <Skeleton className="h-16 w-full" />
                  <Skeleton className="h-16 w-full" />
                  <Skeleton className="h-16 w-full" />
                </div>
                <Skeleton className="h-11 w-full" />
                <Skeleton className="h-11 w-full" />
              </div>
            ) : (
              <>
                <div className="mt-4 grid grid-cols-3 gap-2.5">
                  <div className="rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-3 py-2.5">
                    <p className="text-[11px] font-medium text-[#166534]">
                      Cumplen
                    </p>
                    <p className="mt-0.5 font-display text-xl font-bold text-[#14532D]">
                      {metricas.reportesCumplen}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3 py-2.5">
                    <p className="text-[11px] font-medium text-[#92400E]">
                      Por evaluar
                    </p>
                    <p className="mt-0.5 font-display text-xl font-bold text-[#78350F]">
                      {metricas.reportesPorEvaluar}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#FECACA] bg-[#FEE2E2] px-3 py-2.5">
                    <p className="text-[11px] font-medium text-[#B91C1C]">
                      En riesgo
                    </p>
                    <p className="mt-0.5 font-display text-xl font-bold text-[#991B1B]">
                      {metricas.reportesEnRiesgo}
                    </p>
                  </div>
                </div>

                {metricas.reportesRecientes.length === 0 ? (
                  <p className="mt-4 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-center text-xs text-[#64748B]">
                    No hay reportes académicos registrados para este periodo.
                  </p>
                ) : (
                  <ul className="mt-4 divide-y divide-[#F1F5F9]">
                    {metricas.reportesRecientes.map((reporte) => {
                      const programa = resolverNombrePrograma(
                        reporte.nombrePrograma,
                        reporte.programaBecaId,
                      );
                      const estadoBadge: {
                        label: string;
                        variant: BadgeVariant;
                      } =
                        reporte.evaluacion === null
                          ? { label: "Por evaluar", variant: "warning" }
                          : reporte.evaluacion.cumpleCondiciones
                            ? { label: "Cumple", variant: "success" }
                            : { label: "Incumple", variant: "danger" };

                      return (
                        <li
                          key={reporte.id}
                          className="flex items-center justify-between gap-3 py-2.5"
                        >
                          <div className="min-w-0">
                            <p className="truncate text-xs font-semibold text-[#0F172A]">
                              {referenciaBeca(reporte)} · {programa}
                            </p>
                            <p className="text-xs text-[#64748B]">
                              Promedio {formatearPromedio(reporte.promedioPeriodo)} / 20
                            </p>
                          </div>
                          <Badge variant={estadoBadge.variant}>
                            {estadoBadge.label}
                          </Badge>
                        </li>
                      );
                    })}
                  </ul>
                )}
              </>
            )}
          </article>
        </section>
      )}
    </div>
  );
}
