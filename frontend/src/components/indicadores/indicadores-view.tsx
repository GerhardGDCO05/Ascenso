"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  AlertTriangle,
  BarChart3,
  CheckCircle2,
  Clock,
  Filter,
  Lock,
  RefreshCw,
  RotateCcw,
  ShieldAlert,
  ShieldCheck,
  Users,
  Wallet,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import {
  GraficoDesgloseProgramas,
  type FilaIndicadorDesglose,
} from "@/components/indicadores/grafico-desglose-programas";
import { GraficoPresupuestoMoneda } from "@/components/indicadores/grafico-presupuesto-moneda";
import {
  construirEtiquetasRespaldo,
  construirUrlIndicadores,
  esErrorAccesoRestringido,
  esErrorSegundoFactorRequerido,
  formatearEntero,
  formatearFechaHoraCaracas,
  formatearMonto,
  formatearMontoConMoneda,
  formatearPorcentaje,
  obtenerMetaEstadoConexion,
  obtenerMonedasCombinadas,
  resolverNombreEtiqueta,
  sanearIdFiltroInicial,
  sanearMonedaInicial,
  tieneFiltrosActivos,
  type FiltrosIndicadoresEstado,
} from "@/components/indicadores/indicadores-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerIndicadoresDireccion } from "@/lib/api/ms-aud/indicadores.service";
import type { PanelIndicadoresDireccionDto } from "@/lib/api/ms-aud/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  crearConexionIndicadoresHub,
  detenerConexionIndicadoresHub,
  iniciarConexionIndicadoresHub,
  type EstadoConexionIndicadores,
} from "@/lib/realtime/indicadores-hub";

const DEBOUNCE_ACTUALIZACION_MS = 450;
const INTERVALO_RESPALDO_MS = 30_000;
const COOLDOWN_FOCO_MS = 15_000;

export interface IndicadoresViewProps {
  initialPeriodoAcademicoId?: string;
  initialProgramaBecaId?: string;
  initialMoneda?: string;
}

function SkeletonPanelIndicadores() {
  return (
    <div className="mx-auto max-w-[1380px] space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="space-y-2">
          <Skeleton className="h-8 w-64" />
          <Skeleton className="h-4 w-96 max-w-full" />
        </div>
        <Skeleton className="h-10 w-32 rounded-lg" />
      </div>
      <div className="grid grid-cols-1 gap-3 rounded-xl border border-[#E2E8F0] bg-white p-4 sm:grid-cols-3">
        <Skeleton className="h-10 w-full rounded-lg" />
        <Skeleton className="h-10 w-full rounded-lg" />
        <Skeleton className="h-10 w-full rounded-lg" />
      </div>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Skeleton className="h-32 w-full rounded-xl" />
        <Skeleton className="h-32 w-full rounded-xl" />
        <Skeleton className="h-32 w-full rounded-xl" />
        <Skeleton className="h-32 w-full rounded-xl" />
      </div>
      <Skeleton className="h-56 w-full rounded-xl" />
      <Skeleton className="h-72 w-full rounded-xl" />
    </div>
  );
}

function EstadoAccesoRestringido() {
  return (
    <div className="mx-auto max-w-2xl rounded-xl border border-[#E2E8F0] bg-white p-8 text-center shadow-xs">
      <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[#FFF7ED] text-[#EA580C]">
        <ShieldAlert className="h-6 w-6" />
      </span>
      <h1 className="mt-4 font-display text-xl font-semibold text-[#0F172A]">
        Acceso restringido
      </h1>
      <p className="mt-2 text-sm text-[#475569]">
        Tu cuenta no tiene habilitada la consulta del panel de indicadores institucionales. Si
        necesitas acceso, solicítalo al equipo de administración de la plataforma.
      </p>
    </div>
  );
}

function EstadoSegundoFactorRequerido({
  verificando,
  error,
  onReintentar,
}: {
  verificando: boolean;
  error?: unknown;
  onReintentar: () => void;
}) {
  return (
    <div className="mx-auto max-w-2xl rounded-xl border border-[#FED7AA] bg-white p-8 text-center shadow-xs">
      <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[#FFF7ED] text-[#EA580C]">
        <Lock className="h-6 w-6" />
      </span>
      <h1 className="mt-4 font-display text-xl font-semibold text-[#0F172A]">
        Verificación en dos pasos requerida
      </h1>
      <p className="mt-2 text-sm leading-relaxed text-[#475569]">
        Para consultar el panel de indicadores institucionales debes iniciar sesión con la
        verificación en dos pasos activa en tu cuenta. Cierra sesión e ingresa nuevamente
        completando tu código de verificación.
      </p>
      {error !== null && error !== undefined && (
        <ProblemAlert
          error={error}
          ocultarMetadatosTecnicos
          className="mt-4 text-left"
        />
      )}
      <div className="mt-5 flex justify-center">
        <button
          type="button"
          onClick={onReintentar}
          disabled={verificando}
          className="inline-flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9] disabled:cursor-not-allowed disabled:opacity-60"
        >
          <RefreshCw className={`h-4 w-4 ${verificando ? "animate-spin text-[#F97316]" : ""}`} />
          {verificando ? "Verificando..." : "Volver a verificar"}
        </button>
      </div>
    </div>
  );
}

function IndicadoresContenido({
  initialPeriodoAcademicoId,
  initialProgramaBecaId,
  initialMoneda,
}: IndicadoresViewProps) {
  const [filtros, setFiltros] = useState<FiltrosIndicadoresEstado>(() => ({
    periodoAcademicoId: sanearIdFiltroInicial(initialPeriodoAcademicoId),
    programaBecaId: sanearIdFiltroInicial(initialProgramaBecaId),
    moneda: sanearMonedaInicial(initialMoneda),
  }));

  const [panel, setPanel] = useState<PanelIndicadoresDireccionDto | null>(null);
  const [cargandoInicial, setCargandoInicial] = useState(true);
  const [actualizando, setActualizando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [requiereSegundoFactor, setRequiereSegundoFactor] = useState(false);
  const [accesoRestringido, setAccesoRestringido] = useState(false);
  const [canalAutorizado, setCanalAutorizado] = useState(false);
  const [estadoConexion, setEstadoConexion] = useState<EstadoConexionIndicadores>("conectando");

  const [cargandoCatalogos, setCargandoCatalogos] = useState(true);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [catalogoPeriodosDisponible, setCatalogoPeriodosDisponible] = useState(true);
  const [catalogoProgramasDisponible, setCatalogoProgramasDisponible] = useState(true);

  const [monedasConocidas, setMonedasConocidas] = useState<string[]>(() => {
    const inicial = sanearMonedaInicial(initialMoneda);
    return inicial ? [inicial] : [];
  });

  const filtrosRef = useRef<FiltrosIndicadoresEstado>(filtros);
  const panelRef = useRef<PanelIndicadoresDireccionDto | null>(null);
  const secuenciaConsultaRef = useRef(0);
  const abortControllerRef = useRef<AbortController | null>(null);
  const debounceTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const ultimaConsultaFocoRef = useRef(0);
  const montadoRef = useRef(true);
  const bloqueoSeguridadRef = useRef(false);

  useEffect(() => {
    montadoRef.current = true;
    return () => {
      montadoRef.current = false;
      abortControllerRef.current?.abort();
      if (debounceTimerRef.current) {
        clearTimeout(debounceTimerRef.current);
        debounceTimerRef.current = null;
      }
    };
  }, []);

  useEffect(() => {
    panelRef.current = panel;
  }, [panel]);

  useEffect(() => {
    filtrosRef.current = filtros;
    if (typeof window === "undefined") {
      return;
    }

    const nuevaUrl = construirUrlIndicadores(filtros);
    if (`${window.location.pathname}${window.location.search}` !== nuevaUrl) {
      window.history.replaceState(null, "", nuevaUrl);
    }
  }, [filtros]);

  useEffect(() => {
    let cancelado = false;
    setCargandoCatalogos(true);

    void Promise.allSettled([
      listarPeriodosAcademicos(),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
    ]).then(([resPeriodos, resProgramas]) => {
      if (cancelado) {
        return;
      }

      if (resPeriodos.status === "fulfilled") {
        setPeriodos(resPeriodos.value);
        setCatalogoPeriodosDisponible(true);
      } else {
        setCatalogoPeriodosDisponible(false);
      }

      if (resProgramas.status === "fulfilled") {
        setProgramas(resProgramas.value.items);
        setCatalogoProgramasDisponible(true);
      } else {
        setCatalogoProgramasDisponible(false);
      }

      setCargandoCatalogos(false);
    });

    return () => {
      cancelado = true;
    };
  }, []);

  const consultarPanel = useCallback(
    async (
      filtrosSolicitados: FiltrosIndicadoresEstado,
      modo: "inicial" | "filtros" | "manual" | "silencioso",
    ) => {
      abortControllerRef.current?.abort();
      const controller = new AbortController();
      abortControllerRef.current = controller;
      const secuencia = ++secuenciaConsultaRef.current;

      if (modo === "inicial") {
        setCargandoInicial(true);
        setErrorCarga(null);
      } else if (modo === "filtros" || modo === "manual") {
        setActualizando(true);
        setErrorCarga(null);
      }

      try {
        const respuesta = await obtenerIndicadoresDireccion(
          {
            periodoAcademicoId: filtrosSolicitados.periodoAcademicoId || undefined,
            programaBecaId: filtrosSolicitados.programaBecaId || undefined,
            moneda: filtrosSolicitados.moneda || undefined,
          },
          { signal: controller.signal },
        );

        if (
          !montadoRef.current ||
          controller.signal.aborted ||
          secuencia !== secuenciaConsultaRef.current
        ) {
          return;
        }

        bloqueoSeguridadRef.current = false;
        setPanel(respuesta);
        setErrorCarga(null);
        setRequiereSegundoFactor(false);
        setAccesoRestringido(false);
        setCanalAutorizado(true);
        setMonedasConocidas((prev) =>
          obtenerMonedasCombinadas(prev, respuesta, filtrosSolicitados.moneda),
        );
      } catch (error) {
        if (
          !montadoRef.current ||
          controller.signal.aborted ||
          secuencia !== secuenciaConsultaRef.current
        ) {
          return;
        }

        if (esErrorSegundoFactorRequerido(error)) {
          bloqueoSeguridadRef.current = true;
          setRequiereSegundoFactor(true);
          setAccesoRestringido(false);
          setCanalAutorizado(false);
          setErrorCarga(null);
          return;
        }

        if (esErrorAccesoRestringido(error)) {
          bloqueoSeguridadRef.current = true;
          setAccesoRestringido(true);
          setRequiereSegundoFactor(false);
          setCanalAutorizado(false);
          setErrorCarga(null);
          return;
        }

        setErrorCarga(error);
      } finally {
        if (montadoRef.current && secuencia === secuenciaConsultaRef.current) {
          setCargandoInicial(false);
          setActualizando(false);
        }
      }
    },
    [],
  );

  useEffect(() => {
    void consultarPanel(filtros, panelRef.current ? "filtros" : "inicial");
  }, [filtros, consultarPanel]);

  useEffect(() => {
    if (!canalAutorizado) {
      return;
    }

    let activo = true;

    const programarRefresco = () => {
      if (!activo || bloqueoSeguridadRef.current) {
        return;
      }

      if (debounceTimerRef.current) {
        clearTimeout(debounceTimerRef.current);
      }

      debounceTimerRef.current = setTimeout(() => {
        debounceTimerRef.current = null;
        if (activo && !bloqueoSeguridadRef.current) {
          void consultarPanel(filtrosRef.current, "silencioso");
        }
      }, DEBOUNCE_ACTUALIZACION_MS);
    };

    const connection = crearConexionIndicadoresHub({
      onIndicadoresActualizados: () => {
        programarRefresco();
      },
      onCambioEstadoConexion: (nuevoEstado) => {
        if (activo) {
          setEstadoConexion(nuevoEstado);
        }
      },
      onReconnected: () => {
        if (activo && !bloqueoSeguridadRef.current) {
          void consultarPanel(filtrosRef.current, "silencioso");
        }
      },
    });

    void iniciarConexionIndicadoresHub(
      connection,
      (nuevoEstado) => {
        if (activo) {
          setEstadoConexion(nuevoEstado);
        }
      },
      () => activo,
    );

    return () => {
      activo = false;
      if (debounceTimerRef.current) {
        clearTimeout(debounceTimerRef.current);
        debounceTimerRef.current = null;
      }
      void detenerConexionIndicadoresHub(connection);
    };
  }, [canalAutorizado, consultarPanel]);

  useEffect(() => {
    if (!canalAutorizado || estadoConexion !== "respaldo") {
      return;
    }

    const refrescarSilencioso = () => {
      if (bloqueoSeguridadRef.current) {
        return;
      }
      if (typeof document !== "undefined" && document.visibilityState !== "visible") {
        return;
      }
      void consultarPanel(filtrosRef.current, "silencioso");
    };

    const refrescarConCooldown = () => {
      if (bloqueoSeguridadRef.current) {
        return;
      }
      const ahora = Date.now();
      if (ahora - ultimaConsultaFocoRef.current < COOLDOWN_FOCO_MS) {
        return;
      }
      ultimaConsultaFocoRef.current = ahora;
      refrescarSilencioso();
    };

    const manejarCambioVisibilidad = () => {
      if (document.visibilityState === "visible") {
        refrescarConCooldown();
      }
    };

    const intervaloId = setInterval(refrescarSilencioso, INTERVALO_RESPALDO_MS);
    window.addEventListener("focus", refrescarConCooldown);
    document.addEventListener("visibilitychange", manejarCambioVisibilidad);

    return () => {
      clearInterval(intervaloId);
      window.removeEventListener("focus", refrescarConCooldown);
      document.removeEventListener("visibilitychange", manejarCambioVisibilidad);
    };
  }, [canalAutorizado, estadoConexion, consultarPanel]);

  const periodosPorId = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const periodo of periodos) {
      mapa.set(periodo.id.trim().toLowerCase(), `${periodo.nombre} (${periodo.codigo})`);
    }
    return mapa;
  }, [periodos]);

  const programasPorId = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const programa of programas) {
      mapa.set(programa.id.trim().toLowerCase(), `${programa.nombre} (${programa.codigo})`);
    }
    return mapa;
  }, [programas]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    periodosPorId.forEach((nombre, id) => mapa.set(id, nombre));
    programasPorId.forEach((nombre, id) => mapa.set(id, nombre));
    return mapa;
  }, [periodosPorId, programasPorId]);

  const errorHumanizado = useMemo(
    () => (errorCarga ? humanizarErrorServidor(errorCarga, mapaNombresErrores) : null),
    [errorCarga, mapaNombresErrores],
  );

  const filasDesglose = useMemo<FilaIndicadorDesglose[]>(() => {
    if (!panel || panel.indicadores.length === 0) {
      return [];
    }

    const respaldoProgramas = construirEtiquetasRespaldo(
      panel.indicadores.map((item) => item.programaBecaId),
      programasPorId,
      "Programa de beca",
    );
    const respaldoPeriodos = construirEtiquetasRespaldo(
      panel.indicadores.map((item) => item.periodoAcademicoId),
      periodosPorId,
      "Periodo académico",
    );

    return panel.indicadores.map((item) => ({
      id: item.id,
      nombrePrograma: resolverNombreEtiqueta(
        item.programaBecaId,
        programasPorId,
        respaldoProgramas,
        "Programa de beca",
      ),
      nombrePeriodo: resolverNombreEtiqueta(
        item.periodoAcademicoId,
        periodosPorId,
        respaldoPeriodos,
        "Periodo académico",
      ),
      item,
    }));
  }, [panel, programasPorId, periodosPorId]);

  const hayFiltrosActivos = tieneFiltrosActivos(filtros);
  const metaConexion = obtenerMetaEstadoConexion(estadoConexion);

  const periodoActivoEnCatalogo =
    !filtros.periodoAcademicoId ||
    periodos.some((p) => p.id.toLowerCase() === filtros.periodoAcademicoId.toLowerCase());
  const programaActivoEnCatalogo =
    !filtros.programaBecaId ||
    programas.some((p) => p.id.toLowerCase() === filtros.programaBecaId.toLowerCase());

  function limpiarFiltros() {
    setFiltros({
      periodoAcademicoId: "",
      programaBecaId: "",
      moneda: "",
    });
  }

  function manejarActualizacionManual() {
    void consultarPanel(filtros, panelRef.current ? "manual" : "inicial");
  }

  if (requiereSegundoFactor) {
    return (
      <EstadoSegundoFactorRequerido
        verificando={cargandoInicial || actualizando}
        error={errorHumanizado}
        onReintentar={manejarActualizacionManual}
      />
    );
  }

  if (accesoRestringido) {
    return <EstadoAccesoRestringido />;
  }

  const resumen = panel?.resumenGlobal ?? null;
  const primerPresupuesto = resumen?.totalesFinancierosPorMoneda[0];
  const otrosPresupuestos = resumen ? resumen.totalesFinancierosPorMoneda.slice(1) : [];
  const becariosEnRiesgo = resumen?.becariosEnRiesgoIncumplimiento ?? 0;
  const hayRiesgo = becariosEnRiesgo > 0;

  return (
    <div className="mx-auto max-w-[1380px] space-y-6">
      <header className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <div className="flex flex-wrap items-center gap-2.5">
            <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
              Panel de Indicadores
            </h1>
            {canalAutorizado && (
              <Badge variant={metaConexion.variant} dot>
                <span title={metaConexion.descripcion}>{metaConexion.label}</span>
              </Badge>
            )}
          </div>
          <p className="mt-1 text-sm text-[#475569]">
            Seguimiento consolidado de postulaciones, aprobación, ejecución presupuestaria y
            permanencia académica.
          </p>
          {panel && (
            <p className="mt-2 inline-flex items-center gap-1.5 text-xs text-[#64748B]">
              <Clock className="h-3.5 w-3.5 shrink-0" />
              <span>
                Última actualización:{" "}
                <strong className="font-medium text-[#475569]">
                  {formatearFechaHoraCaracas(panel.resumenGlobal.ultimaActualizacionTiempoRealUtc)}
                </strong>
              </span>
            </p>
          )}
        </div>

        <div className="flex shrink-0 items-center gap-2">
          <button
            type="button"
            onClick={manejarActualizacionManual}
            disabled={cargandoInicial || actualizando}
            className="inline-flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <RefreshCw className={`h-4 w-4 ${actualizando ? "animate-spin text-[#F97316]" : ""}`} />
            <span>{actualizando ? "Actualizando..." : "Actualizar"}</span>
          </button>
        </div>
      </header>

      <section
        aria-label="Filtros del panel de indicadores"
        className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs sm:p-5"
      >
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[#475569]">
            <Filter className="h-3.5 w-3.5 text-[#F97316]" />
            <span>Filtros</span>
          </div>
          {hayFiltrosActivos && (
            <button
              type="button"
              onClick={limpiarFiltros}
              className="inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs font-medium text-[#EA580C] transition-colors hover:bg-[#FFF7ED]"
            >
              <RotateCcw className="h-3.5 w-3.5" />
              Limpiar filtros
            </button>
          )}
        </div>

        {cargandoCatalogos ? (
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <Skeleton className="h-10 w-full rounded-lg" />
            <Skeleton className="h-10 w-full rounded-lg" />
            <Skeleton className="h-10 w-full rounded-lg" />
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <div>
              <label
                htmlFor="filtro-periodo-indicadores"
                className="mb-1 block text-xs font-medium text-[#475569]"
              >
                Periodo académico
              </label>
              <select
                id="filtro-periodo-indicadores"
                value={filtros.periodoAcademicoId}
                disabled={
                  !catalogoPeriodosDisponible &&
                  periodos.length === 0 &&
                  !filtros.periodoAcademicoId
                }
                onChange={(e) =>
                  setFiltros((prev) => ({ ...prev, periodoAcademicoId: e.target.value }))
                }
                className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] transition-colors focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]"
              >
                <option value="">Todos los periodos</option>
                {!periodoActivoEnCatalogo && filtros.periodoAcademicoId && (
                  <option value={filtros.periodoAcademicoId}>Periodo seleccionado</option>
                )}
                {periodos.map((periodo) => (
                  <option key={periodo.id} value={periodo.id}>
                    {periodo.nombre} ({periodo.codigo}){periodo.esActual ? " · Vigente" : ""}
                  </option>
                ))}
              </select>
              {!catalogoPeriodosDisponible && (
                <p className="mt-1 text-[11px] text-[#64748B]">
                  Catálogo de periodos temporalmente no disponible.
                </p>
              )}
            </div>

            <div>
              <label
                htmlFor="filtro-programa-indicadores"
                className="mb-1 block text-xs font-medium text-[#475569]"
              >
                Programa de becas
              </label>
              <select
                id="filtro-programa-indicadores"
                value={filtros.programaBecaId}
                disabled={
                  !catalogoProgramasDisponible && programas.length === 0 && !filtros.programaBecaId
                }
                onChange={(e) =>
                  setFiltros((prev) => ({ ...prev, programaBecaId: e.target.value }))
                }
                className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] transition-colors focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]"
              >
                <option value="">Todos los programas</option>
                {!programaActivoEnCatalogo && filtros.programaBecaId && (
                  <option value={filtros.programaBecaId}>Programa seleccionado</option>
                )}
                {programas.map((programa) => (
                  <option key={programa.id} value={programa.id}>
                    {programa.nombre} ({programa.codigo})
                  </option>
                ))}
              </select>
              {!catalogoProgramasDisponible && (
                <p className="mt-1 text-[11px] text-[#64748B]">
                  Catálogo de programas temporalmente no disponible.
                </p>
              )}
            </div>

            <div>
              <label
                htmlFor="filtro-moneda-indicadores"
                className="mb-1 block text-xs font-medium text-[#475569]"
              >
                Moneda
              </label>
              <select
                id="filtro-moneda-indicadores"
                value={filtros.moneda}
                onChange={(e) => setFiltros((prev) => ({ ...prev, moneda: e.target.value }))}
                className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] transition-colors focus:border-[#F97316] focus:outline-none"
              >
                <option value="">Todas</option>
                {monedasConocidas.map((moneda) => (
                  <option key={moneda} value={moneda}>
                    {moneda}
                  </option>
                ))}
              </select>
            </div>
          </div>
        )}
      </section>

      {errorHumanizado !== null && panel !== null && (
        <ProblemAlert
          error={errorHumanizado}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorCarga(null)}
        />
      )}

      {cargandoInicial && panel === null ? (
        <div className="space-y-6">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Skeleton className="h-32 w-full rounded-xl" />
            <Skeleton className="h-32 w-full rounded-xl" />
            <Skeleton className="h-32 w-full rounded-xl" />
            <Skeleton className="h-32 w-full rounded-xl" />
          </div>
          <Skeleton className="h-56 w-full rounded-xl" />
          <Skeleton className="h-72 w-full rounded-xl" />
        </div>
      ) : errorHumanizado !== null && panel === null ? (
        <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <ProblemAlert error={errorHumanizado} ocultarMetadatosTecnicos />
          <div className="flex justify-start">
            <button
              type="button"
              onClick={manejarActualizacionManual}
              className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-medium text-white transition-colors hover:bg-[#EA580C]"
            >
              <RefreshCw className="h-4 w-4" />
              Reintentar
            </button>
          </div>
        </div>
      ) : panel !== null && panel.indicadores.length === 0 ? (
        <EmptyState
          icon={<BarChart3 className="h-5 w-5" />}
          title="No hay indicadores registrados"
          description={
            hayFiltrosActivos
              ? "No se encontraron indicadores que coincidan con los filtros seleccionados. Prueba ajustar o limpiar los filtros para ver el panorama general."
              : "Aún no existen movimientos ni proyecciones registradas para mostrar en el panel."
          }
          action={
            hayFiltrosActivos ? (
              <button
                type="button"
                onClick={limpiarFiltros}
                className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-medium text-white transition-colors hover:bg-[#EA580C]"
              >
                <RotateCcw className="h-4 w-4" />
                Limpiar filtros
              </button>
            ) : undefined
          }
        />
      ) : resumen !== null ? (
        <div className="space-y-6">
          <section
            aria-label="Resumen ejecutivo de indicadores"
            className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4"
          >
            <KpiCard
              label="Postulantes activos del ciclo"
              value={formatearEntero(resumen.postulantesActivosCiclo)}
              accentColor="blue"
              icon={<Users className="h-4 w-4 text-[#3B82F6]" />}
              footer={
                <span className="text-[#475569] tabular-nums">
                  {formatearEntero(resumen.postulantesRecibidos)}{" "}
                  {resumen.postulantesRecibidos === 1
                    ? "postulación recibida"
                    : "postulaciones recibidas"}
                </span>
              }
            />

            <KpiCard
              label="Tasa de aprobación"
              value={formatearPorcentaje(resumen.tasaAprobacionPorcentaje)}
              accentColor="emerald"
              icon={<CheckCircle2 className="h-4 w-4 text-[#10B981]" />}
              footer={
                <span className="text-[#475569] tabular-nums">
                  {formatearEntero(resumen.becasActivadas)}{" "}
                  {resumen.becasActivadas === 1 ? "beca activada" : "becas activadas"} de{" "}
                  {formatearEntero(resumen.postulantesRecibidos)}{" "}
                  {resumen.postulantesRecibidos === 1 ? "recibida" : "recibidas"}
                </span>
              }
            />

            <KpiCard
              label="Presupuesto disponible"
              value={
                primerPresupuesto
                  ? formatearMonto(primerPresupuesto.presupuestoDisponible)
                  : "Sin registros"
              }
              unit={primerPresupuesto?.moneda}
              accentColor="orange"
              icon={<Wallet className="h-4 w-4 text-[#F97316]" />}
              footer={
                !primerPresupuesto ? (
                  <span className="text-[#64748B]">Sin saldos presupuestarios proyectados</span>
                ) : otrosPresupuestos.length === 0 ? (
                  <span className="text-[#475569] tabular-nums">
                    {formatearPorcentaje(primerPresupuesto.porcentajeEjecutado)} ejecutado de{" "}
                    {formatearMontoConMoneda(
                      primerPresupuesto.presupuestoGestionado,
                      primerPresupuesto.moneda,
                    )}
                  </span>
                ) : (
                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className="text-[#64748B]">
                      {otrosPresupuestos.length === 1 ? "Otra moneda:" : "Otras monedas:"}
                    </span>
                    {otrosPresupuestos.map((presupuesto) => (
                      <span
                        key={presupuesto.moneda}
                        className="inline-flex items-center rounded bg-[#F1F5F9] px-1.5 py-0.5 font-semibold text-[#0F172A] tabular-nums"
                      >
                        {formatearMontoConMoneda(
                          presupuesto.presupuestoDisponible,
                          presupuesto.moneda,
                        )}
                      </span>
                    ))}
                  </div>
                )
              }
            />

            <div
              className={
                hayRiesgo
                  ? "flex flex-col rounded-xl ring-2 ring-[#FECACA] [&>*]:flex-1"
                  : "flex flex-col [&>*]:flex-1"
              }
            >
              <KpiCard
                label="Becarios en riesgo de incumplimiento"
                value={formatearEntero(becariosEnRiesgo)}
                accentColor={hayRiesgo ? "amber" : "emerald"}
                icon={
                  hayRiesgo ? (
                    <AlertTriangle className="h-4 w-4 text-[#EF4444]" />
                  ) : (
                    <ShieldCheck className="h-4 w-4 text-[#10B981]" />
                  )
                }
                footer={
                  hayRiesgo ? (
                    <Badge variant="danger" dot>
                      Requiere seguimiento prioritario
                    </Badge>
                  ) : (
                    <span className="font-medium text-[#166534]">
                      Sin alertas de incumplimiento
                    </span>
                  )
                }
              />
            </div>
          </section>

          <GraficoPresupuestoMoneda totales={resumen.totalesFinancierosPorMoneda} />

          <GraficoDesgloseProgramas filas={filasDesglose} />
        </div>
      ) : null}
    </div>
  );
}

export function IndicadoresView(props: IndicadoresViewProps) {
  const { status } = useSession();

  if (status === "loading") {
    return <SkeletonPanelIndicadores />;
  }

  return (
    <PermissionGate
      permission="reportes:leer_institucional"
      fallback={<EstadoAccesoRestringido />}
    >
      <IndicadoresContenido {...props} />
    </PermissionGate>
  );
}
