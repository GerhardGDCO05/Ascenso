"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState } from "react";
import {
  CalendarCheck2,
  CheckCircle2,
  ClipboardList,
  Eye,
  FileText,
  Loader2,
  PauseCircle,
  PlayCircle,
  RefreshCw,
  Search,
  ShieldCheck,
  XCircle,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import {
  AvisoExitoBeca,
  AvisoRolBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import { formatearFecha, formatearFechaHora } from "@/lib/api/ms-becas/formatters";
import {
  consultarPausas,
  evaluarPausa,
  reactivarPausa,
} from "@/lib/api/ms-becas/pausas.service";
import { consultarReportesAcademicos } from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  PausaResumenDto,
  ReporteAcademicoResumenDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { validarJustificacion } from "@/lib/validation/becas-form";

const TAMANO_PAGINA = 10;

type FiltroEstadoPausa =
  | ""
  | "SOLICITADA"
  | "EN_REVISION"
  | "APROBADA_ACTIVA"
  | "REACTIVADA"
  | "RECHAZADA";

const PILLS_ESTADO: ReadonlyArray<{ value: FiltroEstadoPausa; label: string }> = [
  { value: "", label: "Todas" },
  { value: "SOLICITADA", label: "Solicitadas" },
  { value: "EN_REVISION", label: "En revisión" },
  { value: "APROBADA_ACTIVA", label: "Pausas activas" },
  { value: "REACTIVADA", label: "Reactivadas" },
  { value: "RECHAZADA", label: "Rechazadas" },
];

function formatearTamanoBytes(bytes: number): string {
  if (!bytes || bytes <= 0) return "PDF";
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function PausasView() {
  const { esCoordinador, esDireccion, esAuditor, cargandoSesion } = usePermisosBeca();

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);

  const [pagina, setPagina] = useState(1);
  const [busqueda, setBusqueda] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [tipoFiltro, setTipoFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<FiltroEstadoPausa>("");

  const [items, setItems] = useState<PausaResumenDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [seleccionadaId, setSeleccionadaId] = useState<string | null>(null);

  // Dictamen
  const [justificacionDictamen, setJustificacionDictamen] = useState("");
  const [fechaRevisionObligatoria, setFechaRevisionObligatoria] = useState("");
  const [tocadosDictamen, setTocadosDictamen] = useState<Record<string, boolean>>({});
  const [modalDictamen, setModalDictamen] = useState<"aprobar" | "rechazar" | null>(null);
  const [procesandoDictamen, setProcesandoDictamen] = useState(false);
  const [errorDictamen, setErrorDictamen] = useState<unknown>(null);

  // Reactivación
  const [reportesBeca, setReportesBeca] = useState<ReporteAcademicoResumenDto[]>([]);
  const [cargandoReportes, setCargandoReportes] = useState(false);
  const [reporteSeleccionadoId, setReporteSeleccionadoId] = useState("");
  const [justificacionReactivacion, setJustificacionReactivacion] = useState("");
  const [tocadoReactivacion, setTocadoReactivacion] = useState(false);
  const [modalReactivar, setModalReactivar] = useState(false);
  const [reactivando, setReactivando] = useState(false);
  const [errorReactivacion, setErrorReactivacion] = useState<unknown>(null);

  const cargarCatalogos = useCallback(async () => {
    const [progRes, perRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
    ]);
    if (progRes.status === "fulfilled") setProgramas(progRes.value.items ?? []);
    if (perRes.status === "fulfilled") setPeriodos(perRes.value ?? []);
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  const cargarPausas = useCallback(async () => {
    setCargando(true);
    setErrorLista(null);
    try {
      const res = await consultarPausas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busqueda.trim() || undefined,
        programaBecaId: programaFiltro || undefined,
        tipoPausa: tipoFiltro || undefined,
        estado: estadoFiltro || undefined,
      });
      const lista = res.items ?? [];
      setItems(lista);
      setTotalRegistros(res.totalRegistros ?? 0);
      setSeleccionadaId((prev) =>
        prev && lista.some((p) => p.pausaId === prev) ? prev : (lista[0]?.pausaId ?? null),
      );
    } catch (err) {
      setItems([]);
      setTotalRegistros(0);
      setSeleccionadaId(null);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [pagina, busqueda, programaFiltro, tipoFiltro, estadoFiltro]);

  useEffect(() => {
    void cargarPausas();
  }, [cargarPausas]);

  const seleccionada = useMemo(
    () => items.find((p) => p.pausaId === seleccionadaId) ?? null,
    [items, seleccionadaId],
  );

  useEffect(() => {
    setJustificacionDictamen("");
    setFechaRevisionObligatoria(seleccionada?.fechaFinEstimada ?? "");
    setTocadosDictamen({});
    setErrorDictamen(null);
    setJustificacionReactivacion("");
    setTocadoReactivacion(false);
    setErrorReactivacion(null);
    setReporteSeleccionadoId("");
    setReportesBeca([]);

    if (!seleccionada || seleccionada.estado !== "APROBADA_ACTIVA") {
      return;
    }

    let cancelado = false;
    setCargandoReportes(true);
    void consultarReportesAcademicos({
      becaId: seleccionada.becaId,
      pagina: 1,
      tamanoPagina: 20,
    })
      .then((res) => {
        if (cancelado) return;
        const lista = res.items ?? [];
        setReportesBeca(lista);
        if (lista[0]) setReporteSeleccionadoId(lista[0].id);
      })
      .catch(() => {
        if (!cancelado) setReportesBeca([]);
      })
      .finally(() => {
        if (!cancelado) setCargandoReportes(false);
      });

    return () => {
      cancelado = true;
    };
  }, [seleccionada]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  const mapaPeriodosCodigo = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    items.forEach((p) => mapa.set(p.becaId, referenciaBeca(p)));
    return mapa;
  }, [programas, periodos, items]);

  const kpis = useMemo(() => {
    const enRevision = items.filter(
      (p) => p.estado === "SOLICITADA" || p.estado === "EN_REVISION",
    ).length;
    const activas = items.filter((p) => p.estado === "APROBADA_ACTIVA").length;
    const reactivadas = items.filter((p) => p.estado === "REACTIVADA").length;
    return { enRevision, activas, reactivadas };
  }, [items]);

  const errorJustificacionDictamen = validarJustificacion(
    justificacionDictamen,
    10,
    "El sustento de la decisión",
    500,
  );
  const errorFechaRevision = useMemo(() => {
    if (!seleccionada) return null;
    if (!fechaRevisionObligatoria) {
      return "Selecciona la fecha de revisión obligatoria para aprobar la pausa.";
    }
    if (
      fechaRevisionObligatoria < seleccionada.fechaInicio ||
      fechaRevisionObligatoria > seleccionada.fechaFinEstimada
    ) {
      return `La fecha de revisión debe estar entre ${formatearFecha(
        seleccionada.fechaInicio,
      )} y ${formatearFecha(seleccionada.fechaFinEstimada)}.`;
    }
    return null;
  }, [seleccionada, fechaRevisionObligatoria]);

  const errorJustificacionReactivacion = validarJustificacion(
    justificacionReactivacion,
    10,
    "La justificación de reactivación",
    500,
  );

  function intentarDictamen(tipo: "aprobar" | "rechazar") {
    setTocadosDictamen({ justificacion: true, fechaRevision: tipo === "aprobar" });
    setErrorDictamen(null);
    if (errorJustificacionDictamen) return;
    if (tipo === "aprobar" && errorFechaRevision) return;
    setModalDictamen(tipo);
  }

  async function confirmarDictamen() {
    if (!seleccionada || !modalDictamen) return;
    setProcesandoDictamen(true);
    setErrorDictamen(null);
    try {
      const aprobar = modalDictamen === "aprobar";
      await evaluarPausa(seleccionada.pausaId, {
        aprobar,
        justificacionDictamen: justificacionDictamen.trim(),
        fechaRevisionObligatoria: aprobar ? fechaRevisionObligatoria : null,
      });
      setModalDictamen(null);
      setMensajeExito(
        aprobar
          ? `Pausa aprobada para ${referenciaBeca(seleccionada)}. Los desembolsos futuros quedan suspendidos temporalmente.`
          : `Solicitud de pausa rechazada para ${referenciaBeca(seleccionada)}.`,
      );
      await cargarPausas();
    } catch (err) {
      setErrorDictamen(err);
    } finally {
      setProcesandoDictamen(false);
    }
  }

  function intentarReactivar() {
    setTocadoReactivacion(true);
    setErrorReactivacion(null);
    if (!reporteSeleccionadoId) {
      setErrorReactivacion(
        new Error("Selecciona el reporte académico de retorno del becario."),
      );
      return;
    }
    if (errorJustificacionReactivacion) return;
    setModalReactivar(true);
  }

  async function confirmarReactivacion() {
    if (!seleccionada || !reporteSeleccionadoId) return;
    setReactivando(true);
    setErrorReactivacion(null);
    try {
      await reactivarPausa(seleccionada.pausaId, {
        reporteAcademicoId: reporteSeleccionadoId,
        justificacion: justificacionReactivacion.trim(),
      });
      setModalReactivar(false);
      setMensajeExito(
        `Beca ${referenciaBeca(seleccionada)} reactivada correctamente tras validar el reporte académico de retorno.`,
      );
      await cargarPausas();
    } catch (err) {
      setErrorReactivacion(err);
    } finally {
      setReactivando(false);
    }
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );
  const errorDictamenHumanizado = useMemo(
    () => (errorDictamen ? humanizarErrorServidor(errorDictamen, mapaNombresErrores) : null),
    [errorDictamen, mapaNombresErrores],
  );
  const errorReactivacionHumanizado = useMemo(
    () =>
      errorReactivacion
        ? humanizarErrorServidor(errorReactivacion, mapaNombresErrores)
        : null,
    [errorReactivacion, mapaNombresErrores],
  );

  const puedeDictaminar =
    esCoordinador &&
    (seleccionada?.estado === "SOLICITADA" || seleccionada?.estado === "EN_REVISION");
  const puedeReactivar =
    esCoordinador && seleccionada?.estado === "APROBADA_ACTIVA";

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Pausas y Aplazamientos
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Evalúa solicitudes de pausa temporal de becarios, controla fechas de retorno y
            gestiona reactivaciones.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarPausas()}
          disabled={cargando}
          className={CLASE_BOTON_SECUNDARIO}
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
          Actualizar
        </button>
      </section>

      {!cargandoSesion && !esCoordinador && (
        <AvisoRolBeca
          mensaje={
            esDireccion || esAuditor
              ? "Estás consultando pausas y aplazamientos en modo de solo lectura. El dictamen y la reactivación corresponden a Coordinación de Programa."
              : "Tu cuenta no tiene permisos para dictaminar o reactivar pausas."
          }
        />
      )}

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {/* 3 KPIs */}
      <section className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <KpiCard
          label="Solicitudes por atender"
          value={String(kpis.enRevision)}
          accentColor="amber"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEF3C7] text-[#D97706]">
              <ClipboardList className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Solicitadas o en revisión en esta página</span>}
        />
        <KpiCard
          label="Becas en pausa activa"
          value={String(kpis.activas)}
          accentColor="blue"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#EFF6FF] text-[#2563EB]">
              <PauseCircle className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Aprobadas y pendientes de retorno</span>}
        />
        <KpiCard
          label="Reactivadas en página"
          value={String(kpis.reactivadas)}
          accentColor="emerald"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#DCFCE7] text-[#15803D]">
              <CalendarCheck2 className="h-4 w-4" />
            </span>
          }
          footer={
            <span className="text-[#64748B]">Total encontrado: {totalRegistros}</span>
          }
        />
      </section>

      {/* Filtros */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="text"
              value={busqueda}
              onChange={(event) => {
                setBusqueda(event.target.value);
                setPagina(1);
              }}
              placeholder="Buscar por código de beca, número de solicitud o cédula..."
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <select
            value={programaFiltro}
            onChange={(event) => {
              setProgramaFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por programa de beca"
          >
            <option value="">Todos los programas</option>
            {programas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
          </select>

          <select
            value={tipoFiltro}
            onChange={(event) => {
              setTipoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por tipo de pausa"
          >
            <option value="">Todos los tipos</option>
            <option value="PAUSA">Pausa temporal</option>
            <option value="APLAZAMIENTO">Aplazamiento</option>
          </select>
        </div>

        <div className="mt-3 flex flex-wrap items-center gap-1.5">
          {PILLS_ESTADO.map((pill) => {
            const activo = estadoFiltro === pill.value;
            return (
              <button
                key={pill.label}
                type="button"
                onClick={() => {
                  setEstadoFiltro(pill.value);
                  setPagina(1);
                }}
                className={`h-8 rounded-full border px-3 text-xs font-semibold transition-colors ${
                  activo
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                    : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                }`}
              >
                {pill.label}
              </button>
            );
          })}
        </div>
      </section>

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setErrorLista(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {cargando ? (
        <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
          <Skeleton className="h-96 rounded-xl lg:col-span-7" />
          <Skeleton className="h-96 rounded-xl lg:col-span-5" />
        </div>
      ) : items.length === 0 && !errorLista ? (
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <EmptyState
            icon={<PauseCircle className="h-5 w-5" />}
            title="No se encontraron solicitudes de pausa"
            description={
              busqueda || programaFiltro || tipoFiltro || estadoFiltro
                ? "Ajusta los filtros de búsqueda, programa, tipo o estado para revisar otras solicitudes."
                : "Aún no existen solicitudes de pausa o aplazamiento registradas dentro del alcance de tu cuenta."
            }
          />
        </div>
      ) : items.length > 0 ? (
        <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-12">
          {/* Tabla izquierda */}
          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs lg:col-span-7">
            <div className="overflow-x-auto">
              <table className="w-full min-w-[620px] border-collapse text-left">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Beca / Documento</th>
                    <th className="px-4 py-3">Motivo</th>
                    <th className="px-4 py-3">Duración</th>
                    <th className="px-4 py-3">Estado</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-sm">
                  {items.map((pausa) => {
                    const activa = pausa.pausaId === seleccionadaId;
                    return (
                      <tr
                        key={pausa.pausaId}
                        onClick={() => setSeleccionadaId(pausa.pausaId)}
                        className={`cursor-pointer transition-colors ${
                          activa
                            ? "border-l-4 border-l-[#F97316] bg-[#FFF7ED]/70"
                            : "border-l-4 border-l-transparent hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {codigoVisible(pausa.codigoBeca) || `Inicio el ${formatearFecha(pausa.fechaInicio)}`}
                          </div>
                          <div className="text-xs text-[#64748B]">
                            {pausa.numeroDocumentoEstudiante || "Documento registrado"}
                          </div>
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="line-clamp-1 max-w-[200px] text-xs font-medium text-[#0F172A]">
                            {textoVisible(pausa.motivo, "—")}
                          </div>
                          <div className="text-[11px] text-[#64748B]">
                            {etiquetaCodigo(pausa.tipoPausa)}
                          </div>
                        </td>
                        <td className="px-4 py-3.5 text-xs text-[#475569]">
                          <div className="font-semibold text-[#0F172A]">
                            {pausa.duracionPeriodosSolicitada}{" "}
                            {pausa.duracionPeriodosSolicitada === 1 ? "periodo" : "periodos"}
                          </div>
                          <div>
                            retorno {formatearFecha(pausa.fechaFinEstimada)}
                          </div>
                        </td>
                        <td className="px-4 py-3.5">
                          <Badge variant={varianteEstado(pausa.estado)}>
                            {etiquetaCodigo(pausa.estado)}
                          </Badge>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            <Pagination
              pagina={pagina}
              tamanoPagina={TAMANO_PAGINA}
              totalRegistros={totalRegistros}
              onChangePagina={setPagina}
              etiquetaEntidad="solicitudes"
            />
          </section>

          {/* Panel derecho */}
          <div className="space-y-4 lg:sticky lg:top-6 lg:col-span-5">
            <aside className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              {seleccionada ? (
                <div className="space-y-4">
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <h2 className="font-display text-base font-bold text-[#0F172A]">
                        {codigoVisible(seleccionada.codigoBeca) || "Solicitud de pausa"}
                      </h2>
                      <p className="mt-0.5 text-xs text-[#64748B]">
                        {seleccionada.nombrePrograma ||
                          mapaProgramas.get(seleccionada.programaBecaId) ||
                          "Programa de beca"}
                        {seleccionada.numeroDocumentoEstudiante
                          ? ` · ${seleccionada.numeroDocumentoEstudiante}`
                          : ""}
                      </p>
                    </div>
                    <Badge variant={varianteEstado(seleccionada.estado)}>
                      {etiquetaCodigo(seleccionada.estado)}
                    </Badge>
                  </div>

                  {(seleccionada.estado === "SOLICITADA" ||
                    seleccionada.estado === "EN_REVISION" ||
                    seleccionada.estado === "APROBADA_ACTIVA") && (
                    <div className="flex items-center justify-between gap-2 rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-3 py-2 text-xs text-[#1D4ED8]">
                      <span className="flex items-center gap-1.5 font-semibold">
                        <ShieldCheck className="h-4 w-4 shrink-0" />
                        Reserva de cupo protegida
                      </span>
                      <span className="text-[11px] font-medium">Derecho vigente al retornar</span>
                    </div>
                  )}

                  {Boolean(errorDictamenHumanizado) && (
                    <ProblemAlert
                      error={errorDictamenHumanizado}
                      onDismiss={() => setErrorDictamen(null)}
                      ocultarMetadatosTecnicos
                    />
                  )}

                  <div>
                    <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                      Motivo detallado del becario
                    </p>
                    <p className="mt-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs leading-relaxed text-[#334155]">
                      {textoVisible(seleccionada.motivo, "—")}
                    </p>
                  </div>

                  <div className="grid grid-cols-2 gap-3 text-xs">
                    <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                      <p className="text-[#64748B]">Inicio solicitado</p>
                      <p className="mt-0.5 font-bold text-[#0F172A]">
                        {formatearFecha(seleccionada.fechaInicio)}
                      </p>
                    </div>
                    <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                      <p className="text-[#64748B]">Retorno estimado</p>
                      <p className="mt-0.5 font-bold text-[#0F172A]">
                        {formatearFecha(seleccionada.fechaFinEstimada)}
                      </p>
                    </div>
                  </div>

                  {/* Soporte PDF */}
                  {seleccionada.urlSoportePdf && (
                    <div className="flex items-center justify-between gap-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                      <div className="flex min-w-0 items-center gap-2.5">
                        <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                          <FileText className="h-4 w-4" />
                        </span>
                        <div className="min-w-0">
                          <p className="truncate text-xs font-semibold text-[#0F172A]">
                            Documento de respaldo
                          </p>
                          <p className="text-[11px] text-[#64748B]">
                            PDF · {formatearTamanoBytes(seleccionada.tamanioDocumentoSoporteBytes)}
                          </p>
                        </div>
                      </div>
                      <a
                        href={seleccionada.urlSoportePdf}
                        target="_blank"
                        rel="noreferrer"
                        className={CLASE_BOTON_SECUNDARIO}
                      >
                        <Eye className="h-3.5 w-3.5" />
                        Ver documento
                      </a>
                    </div>
                  )}

                  {puedeDictaminar ? (
                    <div className="space-y-3 border-t border-[#F1F5F9] pt-4">
                      <div>
                        <label htmlFor="fecha-revision-pausa" className={CLASE_ETIQUETA_BECA}>
                          Fecha de revisión obligatoria (para aprobar)
                        </label>
                        <input
                          id="fecha-revision-pausa"
                          type="date"
                          min={seleccionada.fechaInicio}
                          max={seleccionada.fechaFinEstimada}
                          value={fechaRevisionObligatoria}
                          onChange={(event) => setFechaRevisionObligatoria(event.target.value)}
                          onBlur={() =>
                            setTocadosDictamen((prev) => ({ ...prev, fechaRevision: true }))
                          }
                          className={CLASE_CAMPO_BECA}
                        />
                        <p className="mt-1 text-[11px] text-[#64748B]">
                          Debe estar comprendida entre {formatearFecha(seleccionada.fechaInicio)}{" "}
                          y {formatearFecha(seleccionada.fechaFinEstimada)}.
                        </p>
                        {tocadosDictamen.fechaRevision && errorFechaRevision && (
                          <p className="mt-1 text-xs font-medium text-[#DC2626]">
                            {errorFechaRevision}
                          </p>
                        )}
                      </div>

                      <div>
                        <div className="flex items-center justify-between">
                          <label htmlFor="sustento-pausa" className={CLASE_ETIQUETA_BECA}>
                            Sustento de la decisión{" "}
                            <span className="text-[#EF4444]">*</span>
                          </label>
                          <span className="text-[11px] text-[#64748B] tabular-nums">
                            {justificacionDictamen.length} / 500
                          </span>
                        </div>
                        <textarea
                          id="sustento-pausa"
                          maxLength={500}
                          value={justificacionDictamen}
                          onChange={(event) => setJustificacionDictamen(event.target.value)}
                          onBlur={() =>
                            setTocadosDictamen((prev) => ({ ...prev, justificacion: true }))
                          }
                          placeholder="Ingresa el sustento académico o administrativo de la decisión..."
                          className={CLASE_AREA_BECA}
                        />
                        {tocadosDictamen.justificacion && errorJustificacionDictamen && (
                          <p className="mt-1 text-xs font-medium text-[#DC2626]">
                            {errorJustificacionDictamen}
                          </p>
                        )}
                      </div>

                      <div className="grid grid-cols-2 gap-2">
                        <button
                          type="button"
                          onClick={() => intentarDictamen("rechazar")}
                          className={CLASE_BOTON_PELIGRO}
                        >
                          <XCircle className="h-4 w-4" />
                          Rechazar solicitud
                        </button>
                        <button
                          type="button"
                          onClick={() => intentarDictamen("aprobar")}
                          className={CLASE_BOTON_PRIMARIO}
                        >
                          <CheckCircle2 className="h-4 w-4" />
                          Aprobar pausa
                        </button>
                      </div>
                    </div>
                  ) : (
                    seleccionada.justificacionDictamen && (
                      <div className="space-y-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
                        <p className="font-semibold text-[#0F172A]">Dictamen registrado</p>
                        {seleccionada.fechaAprobacion && (
                          <p className="text-[#64748B]">
                            Fecha: {formatearFechaHora(seleccionada.fechaAprobacion)}
                          </p>
                        )}
                        <p className="leading-relaxed text-[#334155]">
                          {textoVisible(seleccionada.justificacionDictamen, "—")}
                        </p>
                      </div>
                    )
                  )}
                </div>
              ) : (
                <p className="text-xs text-[#64748B]">
                  Selecciona una solicitud para revisar su detalle.
                </p>
              )}
            </aside>

            {/* Tarjeta inferior: Reactivación de beca en pausa activa */}
            {puedeReactivar && seleccionada && (
              <section className="space-y-3 rounded-xl border border-[#BFDBFE] bg-white p-5 shadow-xs">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <h3 className="text-sm font-bold text-[#0F172A]">
                      Reactivación de beca en pausa activa
                    </h3>
                    <p className="text-xs text-[#64748B]">
                      {referenciaBeca(seleccionada)} · Selecciona el reporte académico de retorno
                    </p>
                  </div>
                  <Badge variant="info">Pausa activa</Badge>
                </div>

                {Boolean(errorReactivacionHumanizado) && (
                  <ProblemAlert
                    error={errorReactivacionHumanizado}
                    onDismiss={() => setErrorReactivacion(null)}
                    ocultarMetadatosTecnicos
                  />
                )}

                {cargandoReportes ? (
                  <Skeleton className="h-10 w-full rounded-lg" />
                ) : reportesBeca.length === 0 ? (
                  <p className="rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-3 py-2 text-xs text-[#92400E]">
                    Esta beca aún no tiene un reporte académico registrado para validar su retorno.
                    El becario o enlace universitario debe cargarlo primero.
                  </p>
                ) : (
                  <>
                    <div>
                      <label htmlFor="reporte-retorno" className={CLASE_ETIQUETA_BECA}>
                        Reporte académico de retorno <span className="text-[#EF4444]">*</span>
                      </label>
                      <select
                        id="reporte-retorno"
                        value={reporteSeleccionadoId}
                        onChange={(event) => setReporteSeleccionadoId(event.target.value)}
                        className={CLASE_CAMPO_BECA}
                      >
                        {reportesBeca.map((rep) => (
                          <option key={rep.id} value={rep.id}>
                            {mapaPeriodosCodigo.get(rep.periodoAcademicoId) || "Periodo"} ·
                            Promedio {rep.promedioPeriodo.toFixed(2)} ·{" "}
                            {etiquetaCodigo(rep.estado)}
                          </option>
                        ))}
                      </select>
                    </div>

                    <div>
                      <label htmlFor="justificacion-reactivar" className={CLASE_ETIQUETA_BECA}>
                        Justificación de reactivación <span className="text-[#EF4444]">*</span>
                      </label>
                      <textarea
                        id="justificacion-reactivar"
                        maxLength={500}
                        value={justificacionReactivacion}
                        onChange={(event) => setJustificacionReactivacion(event.target.value)}
                        onBlur={() => setTocadoReactivacion(true)}
                        placeholder="Indica el respaldo académico para reactivar la beca..."
                        className={CLASE_AREA_BECA}
                      />
                      {tocadoReactivacion && errorJustificacionReactivacion && (
                        <p className="mt-1 text-xs font-medium text-[#DC2626]">
                          {errorJustificacionReactivacion}
                        </p>
                      )}
                    </div>

                    <button
                      type="button"
                      onClick={intentarReactivar}
                      className="inline-flex h-10 w-full items-center justify-center gap-2 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-4 text-sm font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                    >
                      <PlayCircle className="h-4 w-4" />
                      Reactivar beca
                    </button>
                  </>
                )}
              </section>
            )}
          </div>
        </div>
      ) : null}

      {/* Modal confirmar dictamen */}
      <Modal
        open={Boolean(modalDictamen)}
        onClose={() => setModalDictamen(null)}
        title={
          modalDictamen === "aprobar"
            ? "Confirmar aprobación de pausa"
            : "Confirmar rechazo de pausa"
        }
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalDictamen(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarDictamen()}
              disabled={procesandoDictamen}
              className={
                modalDictamen === "aprobar"
                  ? CLASE_BOTON_PRIMARIO
                  : "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-50"
              }
            >
              {procesandoDictamen && <Loader2 className="h-4 w-4 animate-spin" />}
              {modalDictamen === "aprobar" ? "Sí, aprobar pausa" : "Sí, rechazar solicitud"}
            </button>
          </>
        }
      >
        <p className="text-sm text-[#475569]">
          {modalDictamen === "aprobar"
            ? `Se aprobará la pausa de ${referenciaBeca(seleccionada)} con revisión programada para el ${formatearFecha(
                fechaRevisionObligatoria,
              )}. Los desembolsos futuros quedarán suspendidos temporalmente mientras la pausa esté activa.`
            : `Se rechazará la solicitud de pausa de ${referenciaBeca(seleccionada)} con el sustento registrado.`}
        </p>
      </Modal>

      {/* Modal confirmar reactivación */}
      <Modal
        open={modalReactivar}
        onClose={() => setModalReactivar(false)}
        title="Confirmar reactivación de beca"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalReactivar(false)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarReactivacion()}
              disabled={reactivando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {reactivando && <Loader2 className="h-4 w-4 animate-spin" />}
              Sí, reactivar beca
            </button>
          </>
        }
      >
        <p className="text-sm text-[#475569]">
          Se finalizará la pausa activa de <strong>{referenciaBeca(seleccionada)}</strong> y se
          levantará la suspensión de desembolsos asociada.
        </p>
      </Modal>
    </div>
  );
}
