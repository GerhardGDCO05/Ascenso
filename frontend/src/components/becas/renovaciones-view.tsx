"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState } from "react";
import {
  AlertCircle,
  Check,
  CheckCircle2,
  ExternalLink,
  Loader2,
  RefreshCw,
  Search,
  X,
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
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerBeca } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import {
  consultarRenovaciones,
  evaluarRenovacion,
} from "@/lib/api/ms-becas/renovaciones.service";
import { consultarReportesAcademicos } from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  BecaDto,
  RenovacionResumenDto,
  ReporteAcademicoResumenDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { validarJustificacion } from "@/lib/validation/becas-form";

const TAMANO_PAGINA = 10;

type FiltroEstadoRenovacion =
  | ""
  | "SOLICITADA_EN_CURSO"
  | "APROBADA"
  | "RECHAZADA"
  | "EXPIRADA_CONCLUIDA";

const PILLS_ESTADO: ReadonlyArray<{ value: FiltroEstadoRenovacion; label: string }> = [
  { value: "", label: "Todas" },
  { value: "SOLICITADA_EN_CURSO", label: "En revisión" },
  { value: "APROBADA", label: "Aprobadas" },
  { value: "RECHAZADA", label: "Rechazadas" },
  { value: "EXPIRADA_CONCLUIDA", label: "Expiradas" },
];

export function RenovacionesView() {
  const { esCoordinador, esDireccion, esAuditor, cargandoSesion } = usePermisosBeca();

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);

  const [pagina, setPagina] = useState(1);
  const [busqueda, setBusqueda] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<FiltroEstadoRenovacion>("");

  const [items, setItems] = useState<RenovacionResumenDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [seleccionadaId, setSeleccionadaId] = useState<string | null>(null);
  const [detalleBeca, setDetalleBeca] = useState<BecaDto | null>(null);
  const [ultimoReporte, setUltimoReporte] = useState<ReporteAcademicoResumenDto | null>(null);
  const [cargandoContexto, setCargandoContexto] = useState(false);

  const [motivoDecision, setMotivoDecision] = useState("");
  const [motivoTocado, setMotivoTocado] = useState(false);
  const [confirmacionDecision, setConfirmacionDecision] = useState<"aprobar" | "rechazar" | null>(
    null,
  );
  const [procesandoDecision, setProcesandoDecision] = useState(false);
  const [errorDecision, setErrorDecision] = useState<unknown>(null);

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

  const cargarRenovaciones = useCallback(async () => {
    setCargando(true);
    setErrorLista(null);
    try {
      const res = await consultarRenovaciones({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busqueda.trim() || undefined,
        programaBecaId: programaFiltro || undefined,
        periodoAcademicoId: periodoFiltro || undefined,
        estado: estadoFiltro || undefined,
      });
      const lista = res.items ?? [];
      setItems(lista);
      setTotalRegistros(res.totalRegistros ?? 0);
      setSeleccionadaId((prev) =>
        prev && lista.some((item) => item.id === prev) ? prev : (lista[0]?.id ?? null),
      );
    } catch (err) {
      setItems([]);
      setTotalRegistros(0);
      setSeleccionadaId(null);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [pagina, busqueda, programaFiltro, periodoFiltro, estadoFiltro]);

  useEffect(() => {
    void cargarRenovaciones();
  }, [cargarRenovaciones]);

  const seleccionada = useMemo(
    () => items.find((i) => i.id === seleccionadaId) ?? null,
    [items, seleccionadaId],
  );

  useEffect(() => {
    if (!seleccionada) {
      setDetalleBeca(null);
      setUltimoReporte(null);
      return;
    }

    let cancelado = false;
    setCargandoContexto(true);
    setMotivoDecision("");
    setMotivoTocado(false);
    setErrorDecision(null);

    void Promise.allSettled([
      obtenerBeca(seleccionada.becaId),
      consultarReportesAcademicos({
        becaId: seleccionada.becaId,
        pagina: 1,
        tamanoPagina: 5,
      }),
    ]).then(([becaRes, repRes]) => {
      if (cancelado) return;
      setDetalleBeca(becaRes.status === "fulfilled" ? becaRes.value : null);
      setUltimoReporte(
        repRes.status === "fulfilled" ? (repRes.value.items?.[0] ?? null) : null,
      );
      setCargandoContexto(false);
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
    items.forEach((i) => mapa.set(i.becaId, referenciaBeca(i)));
    return mapa;
  }, [programas, periodos, items]);

  const errorMotivo = validarJustificacion(
    motivoDecision,
    10,
    "La justificación de la decisión",
    500,
  );

  function intentarAbrirConfirmacion(tipo: "aprobar" | "rechazar") {
    setMotivoTocado(true);
    setErrorDecision(null);
    if (errorMotivo) return;
    setConfirmacionDecision(tipo);
  }

  async function confirmarEvaluacion() {
    if (!seleccionada || !confirmacionDecision) return;
    setProcesandoDecision(true);
    setErrorDecision(null);
    try {
      const aprobar = confirmacionDecision === "aprobar";
      await evaluarRenovacion(seleccionada.id, {
        aprobar,
        motivoDecision: motivoDecision.trim(),
      });
      setConfirmacionDecision(null);
      setMensajeExito(
        aprobar
          ? `Renovación aprobada para ${referenciaBeca(seleccionada)}. La beca anterior pasó a estado Renovada y se generó la continuidad.`
          : `Renovación rechazada para ${referenciaBeca(seleccionada)}.`,
      );
      await cargarRenovaciones();
    } catch (err) {
      setErrorDecision(err);
    } finally {
      setProcesandoDecision(false);
    }
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );
  const errorDecisionHumanizado = useMemo(
    () => (errorDecision ? humanizarErrorServidor(errorDecision, mapaNombresErrores) : null),
    [errorDecision, mapaNombresErrores],
  );

  const condiciones = detalleBeca?.oferta?.condicionesSnapshot ?? null;
  const puedeDecidir =
    esCoordinador && seleccionada?.estado === "SOLICITADA_EN_CURSO";

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Solicitudes de Renovación
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Evalúa el cumplimiento académico de cada becario y decide la continuidad de su beca
            para el próximo periodo.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarRenovaciones()}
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
              ? "Estás consultando las solicitudes de renovación en modo de solo lectura. La decisión final corresponde a Coordinación de Programa."
              : "Tu cuenta no tiene permisos para evaluar solicitudes de renovación."
          }
        />
      )}

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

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
              placeholder="Buscar por código de beca o cédula..."
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <select
            value={periodoFiltro}
            onChange={(event) => {
              setPeriodoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por periodo solicitado"
          >
            <option value="">Todos los periodos</option>
            {periodos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.codigo} · {p.nombre}
              </option>
            ))}
          </select>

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
            icon={<RefreshCw className="h-5 w-5" />}
            title="No se encontraron solicitudes de renovación"
            description={
              busqueda || periodoFiltro || programaFiltro || estadoFiltro
                ? "Ajusta los filtros de búsqueda, periodo, programa o estado para revisar otras solicitudes."
                : "Aún no existen solicitudes de renovación registradas dentro del alcance de tu cuenta."
            }
          />
        </div>
      ) : items.length > 0 ? (
        <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-12">
          {/* Tabla izquierda */}
          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs lg:col-span-7">
            <div className="overflow-x-auto">
              <table className="w-full min-w-[600px] border-collapse text-left">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Beca / Documento</th>
                    <th className="px-4 py-3">Periodos</th>
                    <th className="px-4 py-3">Rendimiento</th>
                    <th className="px-4 py-3">Monto</th>
                    <th className="px-4 py-3">Estado</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-sm">
                  {items.map((item) => {
                    const activa = item.id === seleccionadaId;
                    const origen = mapaPeriodosCodigo.get(item.periodoOrigenId) || "Origen";
                    const destino =
                      mapaPeriodosCodigo.get(item.periodoSolicitadoId) || "Solicitado";
                    return (
                      <tr
                        key={item.id}
                        onClick={() => setSeleccionadaId(item.id)}
                        className={`cursor-pointer transition-colors ${
                          activa
                            ? "border-l-4 border-l-[#F97316] bg-[#FFF7ED]/70"
                            : "border-l-4 border-l-transparent hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {codigoVisible(item.codigoBeca) ||
                              item.nombrePrograma || mapaProgramas.get(item.programaBecaId) || "Programa de beca"}
                          </div>
                          <div className="text-xs text-[#64748B]">
                            {item.numeroDocumentoEstudiante || "Documento registrado"}
                          </div>
                        </td>
                        <td className="px-4 py-3.5 text-xs font-medium text-[#475569]">
                          {origen} → {destino}
                        </td>
                        <td className="px-4 py-3.5 text-xs">
                          <span
                            className={`inline-flex items-center gap-1 font-semibold ${
                              item.cumpleRendimientoAcademico
                                ? "text-[#15803D]"
                                : "text-[#DC2626]"
                            }`}
                          >
                            {item.cumpleRendimientoAcademico ? (
                              <CheckCircle2 className="h-3.5 w-3.5" />
                            ) : (
                              <AlertCircle className="h-3.5 w-3.5" />
                            )}
                            {item.cumpleRendimientoAcademico ? "Cumple" : "En alerta"}
                          </span>
                        </td>
                        <td className="px-4 py-3.5 text-xs font-semibold text-[#0F172A] tabular-nums">
                          {formatearMonedaUsd(item.montoSolicitado)}
                        </td>
                        <td className="px-4 py-3.5">
                          <Badge variant={varianteEstado(item.estado)}>
                            {etiquetaCodigo(item.estado)}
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

          {/* Panel derecho: Evaluación de renovación */}
          <aside className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs lg:sticky lg:top-6 lg:col-span-5">
            {seleccionada ? (
              <div className="space-y-5">
                <div className="flex items-start justify-between gap-3 border-b border-[#F1F5F9] pb-4">
                  <div>
                    <h2 className="font-display text-base font-bold text-[#0F172A]">
                      Evaluación de renovación
                      {codigoVisible(seleccionada.codigoBeca) && ` · ${codigoVisible(seleccionada.codigoBeca)}`}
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
                  <span className="inline-flex shrink-0 items-center rounded-full border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1 text-[11px] font-semibold text-[#EA580C]">
                    {mapaPeriodosCodigo.get(seleccionada.periodoOrigenId) || "Origen"} →{" "}
                    {mapaPeriodosCodigo.get(seleccionada.periodoSolicitadoId) || "Siguiente"}
                  </span>
                </div>

                {Boolean(errorDecisionHumanizado) && (
                  <ProblemAlert
                    error={errorDecisionHumanizado}
                    onDismiss={() => setErrorDecision(null)}
                    ocultarMetadatosTecnicos
                  />
                )}

                {/* Resumen de la solicitud */}
                <div className="grid grid-cols-2 gap-3 text-xs">
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                    <p className="text-[#64748B]">Monto solicitado</p>
                    <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                      {formatearMonedaUsd(seleccionada.montoSolicitado)}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                    <p className="text-[#64748B]">Presupuesto disponible</p>
                    <p
                      className={`mt-0.5 text-sm font-bold ${
                        seleccionada.tienePresupuestoDisponible
                          ? "text-[#15803D]"
                          : "text-[#DC2626]"
                      }`}
                    >
                      {seleccionada.tienePresupuestoDisponible ? "Disponible" : "Insuficiente"}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                    <p className="text-[#64748B]">Fecha de solicitud</p>
                    <p className="mt-0.5 font-semibold text-[#0F172A]">
                      {formatearFechaHora(seleccionada.fechaSolicitud)}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                    <p className="text-[#64748B]">Límite de ventana</p>
                    <p className="mt-0.5 font-semibold text-[#0F172A]">
                      {formatearFecha(seleccionada.fechaLimiteVentanaRenovacion)}
                    </p>
                  </div>
                </div>

                {/* Condiciones de permanencia congeladas */}
                <div className="space-y-2">
                  <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    Cumplimiento de permanencia congelada
                  </p>
                  {cargandoContexto ? (
                    <Skeleton className="h-28 w-full rounded-xl" />
                  ) : (
                    <div className="space-y-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                      <div className="flex items-center justify-between gap-2">
                        <span className="flex items-center gap-1.5 font-medium text-[#0F172A]">
                          {seleccionada.cumpleRendimientoAcademico ? (
                            <CheckCircle2 className="h-4 w-4 text-[#15803D]" />
                          ) : (
                            <AlertCircle className="h-4 w-4 text-[#DC2626]" />
                          )}
                          Promedio:{" "}
                          {ultimoReporte
                            ? `${ultimoReporte.promedioPeriodo.toFixed(2)} / 20`
                            : seleccionada.cumpleRendimientoAcademico
                              ? "Cumple requisito"
                              : "Pendiente o bajo mínimo"}
                        </span>
                        {condiciones && (
                          <span className="text-[#64748B]">
                            (mín. {condiciones.promedioMinimoRenovacion.toFixed(2)})
                          </span>
                        )}
                      </div>

                      {condiciones && (
                        <>
                          <div className="flex items-center justify-between gap-2">
                            <span className="text-[#0F172A]">
                              Materias aprobadas:{" "}
                              {ultimoReporte ? ultimoReporte.materiasAprobadas : "—"}
                            </span>
                            <span className="text-[#64748B]">
                              (mín. {condiciones.materiasMinimasAprobadas})
                            </span>
                          </div>
                          <div className="flex items-center justify-between gap-2">
                            <span className="text-[#0F172A]">
                              Materias reprobadas:{" "}
                              {ultimoReporte ? ultimoReporte.materiasReprobadas : "—"}
                            </span>
                            <span className="text-[#64748B]">
                              (máx. {condiciones.maximoMateriasReprobadas})
                            </span>
                          </div>
                          <div className="flex items-center justify-between gap-2">
                            <span className="text-[#0F172A]">
                              Servicio comunitario:{" "}
                              {ultimoReporte?.horasServicioCumplidas ?? "—"} h
                            </span>
                            <span className="text-[#64748B]">
                              (mín. {condiciones.horasServicioPorPeriodo} h)
                            </span>
                          </div>
                        </>
                      )}

                      {detalleBeca && (
                        <div className="border-t border-[#E2E8F0] pt-2 text-[#475569]">
                          Avance actual:{" "}
                          <strong className="text-[#0F172A]">
                            {detalleBeca.periodosCursados} /{" "}
                            {detalleBeca.duracionTotalPeriodos} periodos
                          </strong>
                        </div>
                      )}
                    </div>
                  )}

                  {ultimoReporte?.urlComprobanteNotasFirebase && (
                    <a
                      href={ultimoReporte.urlComprobanteNotasFirebase}
                      target="_blank"
                      rel="noreferrer"
                      className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                      Ver constancia de notas adjunta (PDF)
                    </a>
                  )}
                </div>

                {/* Decisión o solo lectura */}
                {puedeDecidir ? (
                  <div className="space-y-3 border-t border-[#F1F5F9] pt-4">
                    <div>
                      <div className="flex items-center justify-between">
                        <label
                          htmlFor="motivo-renovacion"
                          className="text-xs font-semibold text-[#0F172A]"
                        >
                          Justificación de la decisión{" "}
                          <span className="text-[#EF4444]">*</span>
                        </label>
                        <span className="text-[11px] text-[#64748B] tabular-nums">
                          {motivoDecision.length} / 500
                        </span>
                      </div>
                      <textarea
                        id="motivo-renovacion"
                        value={motivoDecision}
                        maxLength={500}
                        onChange={(event) => setMotivoDecision(event.target.value)}
                        onBlur={() => setMotivoTocado(true)}
                        placeholder="Registra las observaciones académicas que respaldan la aprobación o rechazo..."
                        className={CLASE_AREA_BECA}
                      />
                      {motivoTocado && errorMotivo && (
                        <p className="mt-1 text-xs font-medium text-[#DC2626]">
                          {errorMotivo}
                        </p>
                      )}
                    </div>

                    <div className="flex flex-wrap items-center justify-end gap-2">
                      <button
                        type="button"
                        onClick={() => intentarAbrirConfirmacion("rechazar")}
                        className={CLASE_BOTON_PELIGRO}
                      >
                        <XCircle className="h-4 w-4" />
                        Rechazar renovación
                      </button>
                      <button
                        type="button"
                        onClick={() => intentarAbrirConfirmacion("aprobar")}
                        className={CLASE_BOTON_PRIMARIO}
                      >
                        <Check className="h-4 w-4" />
                        Aprobar renovación
                      </button>
                    </div>
                  </div>
                ) : (
                  <div className="space-y-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                    <div className="flex items-center justify-between">
                      <span className="font-semibold text-[#0F172A]">Estado final</span>
                      <Badge variant={varianteEstado(seleccionada.estado)}>
                        {etiquetaCodigo(seleccionada.estado)}
                      </Badge>
                    </div>
                    {seleccionada.fechaDecision && (
                      <p className="text-[#64748B]">
                        Decidida el {formatearFechaHora(seleccionada.fechaDecision)}
                      </p>
                    )}
                    {seleccionada.motivoDecision && (
                      <p className="leading-relaxed text-[#334155]">
                        {textoVisible(seleccionada.motivoDecision, "—")}
                      </p>
                    )}
                  </div>
                )}
              </div>
            ) : (
              <p className="text-xs text-[#64748B]">
                Selecciona una solicitud de renovación para revisar su detalle.
              </p>
            )}
          </aside>
        </div>
      ) : null}

      {/* Modal de confirmación explícita */}
      <Modal
        open={Boolean(confirmacionDecision)}
        onClose={() => setConfirmacionDecision(null)}
        title={
          confirmacionDecision === "aprobar"
            ? "Confirmar aprobación de renovación"
            : "Confirmar rechazo de renovación"
        }
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setConfirmacionDecision(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarEvaluacion()}
              disabled={procesandoDecision}
              className={
                confirmacionDecision === "aprobar"
                  ? CLASE_BOTON_PRIMARIO
                  : "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-50"
              }
            >
              {procesandoDecision ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : confirmacionDecision === "aprobar" ? (
                <Check className="h-4 w-4" />
              ) : (
                <X className="h-4 w-4" />
              )}
              {confirmacionDecision === "aprobar"
                ? "Sí, aprobar renovación"
                : "Sí, rechazar renovación"}
            </button>
          </>
        }
      >
        <div className="space-y-3 text-sm text-[#475569]">
          <p>
            {confirmacionDecision === "aprobar"
              ? `Se aprobará la renovación de ${referenciaBeca(seleccionada)}. La beca actual pasará a estado Renovada (solo lectura) y se habilitará la continuidad para el periodo solicitado.`
              : `Se rechazará la solicitud de renovación de ${referenciaBeca(seleccionada)} con la justificación registrada.`}
          </p>
        </div>
      </Modal>
    </div>
  );
}
