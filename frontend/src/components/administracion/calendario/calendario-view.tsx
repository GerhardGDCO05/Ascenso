"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useSession } from "next-auth/react";
import {
  AlertTriangle,
  ArrowRight,
  CalendarDays,
  CalendarPlus,
  CalendarRange,
  CheckCircle2,
  Lock,
  Plus,
  RefreshCw,
} from "lucide-react";
import { AdministracionSubnav } from "@/components/administracion/administracion-subnav";
import { ActivarPeriodoModal } from "@/components/administracion/calendario/activar-periodo-modal";
import { PeriodoModal } from "@/components/administracion/calendario/periodo-modal";
import { PermissionGate } from "@/components/auth/permission-gate";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  eliminarPeriodoAcademico,
  listarPeriodosAcademicos,
  obtenerEstadoActivacionCalendario,
} from "@/lib/api/ms-plt/periodos-academicos.service";
import type {
  EstadoActivacionCalendarioDto,
  EstadoPeriodoCodigo,
  PeriodoAcademicoDto,
  ResultadoActivacionPeriodoDto,
} from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { tienePermiso } from "@/lib/auth/permissions";

const MAPA_NOMBRES_VACIO = new Map<string, string>();

type FiltroEstado = "TODOS" | EstadoPeriodoCodigo;

const FILTROS_ESTADO: readonly { valor: FiltroEstado; etiqueta: string }[] = [
  { valor: "TODOS", etiqueta: "Todos" },
  { valor: "PROGRAMADO", etiqueta: "Programado" },
  { valor: "VIGENTE", etiqueta: "Vigente" },
  { valor: "FINALIZADO", etiqueta: "Finalizado" },
];

function formatearFechaCorta(fechaIso: string): string {
  const [anioStr, mesStr, diaStr] = fechaIso.split("-");
  const anio = Number.parseInt(anioStr ?? "", 10);
  const mes = Number.parseInt(mesStr ?? "", 10);
  const dia = Number.parseInt(diaStr ?? "", 10);
  if (Number.isNaN(anio) || Number.isNaN(mes) || Number.isNaN(dia)) {
    return fechaIso;
  }
  const fecha = new Date(Date.UTC(anio, mes - 1, dia));
  return new Intl.DateTimeFormat("es-ES", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    timeZone: "UTC",
  }).format(fecha);
}

export function CalendarioView() {
  const { data: session } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const puedeGestionarCalendario = tienePermiso(permisos, "calendario:gestionar");
  const puedeActivarPeriodo = tienePermiso(permisos, "calendario:activar_periodo");
  const esSoloLectura = !puedeGestionarCalendario && !puedeActivarPeriodo;

  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [estadoActivacion, setEstadoActivacion] = useState<EstadoActivacionCalendarioDto | null>(
    null,
  );
  const [filtroEstado, setFiltroEstado] = useState<FiltroEstado>("TODOS");
  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [modalPeriodoAbierto, setModalPeriodoAbierto] = useState(false);
  const [periodoEditar, setPeriodoEditar] = useState<PeriodoAcademicoDto | null>(null);

  const [periodoActivar, setPeriodoActivar] = useState<PeriodoAcademicoDto | null>(null);

  const [periodoEliminar, setPeriodoEliminar] = useState<PeriodoAcademicoDto | null>(null);
  const [eliminando, setEliminando] = useState(false);
  const [errorEliminar, setErrorEliminar] = useState<unknown>(null);

  const cargarDatos = useCallback(async () => {
    setCargando(true);
    setErrorCarga(null);

    try {
      const lista = await listarPeriodosAcademicos();
      const ordenados = [...lista].sort((a, b) => a.ordenSecuencia - b.ordenSecuencia);
      setPeriodos(ordenados);

      if (puedeActivarPeriodo) {
        try {
          const estado = await obtenerEstadoActivacionCalendario();
          setEstadoActivacion(estado);
        } catch {
          setEstadoActivacion(null);
        }
      } else {
        setEstadoActivacion(null);
      }
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, [puedeActivarPeriodo]);

  useEffect(() => {
    void cargarDatos();
  }, [cargarDatos]);

  const periodoVigente = useMemo(
    () => periodos.find((p) => p.esActual || p.estado === "VIGENTE") ?? null,
    [periodos],
  );

  const siguienteProgramado = useMemo(() => {
    if (puedeActivarPeriodo && estadoActivacion !== null) {
      return estadoActivacion.siguientePeriodoProgramado;
    }
    if (puedeActivarPeriodo) {
      return null;
    }
    const ordenVigente = periodoVigente?.ordenSecuencia ?? 0;
    return (
      periodos.find((p) => p.estado === "PROGRAMADO" && p.ordenSecuencia > ordenVigente) ??
      periodos.find((p) => p.estado === "PROGRAMADO") ??
      null
    );
  }, [puedeActivarPeriodo, estadoActivacion, periodoVigente, periodos]);

  const conteos = useMemo(() => {
    let finalizados = 0;
    let vigentes = 0;
    let programados = 0;
    for (const p of periodos) {
      if (p.estado === "FINALIZADO") finalizados += 1;
      else if (p.estado === "VIGENTE") vigentes += 1;
      else programados += 1;
    }
    return { finalizados, vigentes, programados };
  }, [periodos]);

  const periodosFiltrados = useMemo(() => {
    if (filtroEstado === "TODOS") return periodos;
    return periodos.filter((p) => p.estado === filtroEstado);
  }, [periodos, filtroEstado]);

  const siguienteOrdenSugerido = useMemo(() => {
    if (periodos.length === 0) return 1;
    return Math.max(...periodos.map((p) => p.ordenSecuencia)) + 1;
  }, [periodos]);

  function abrirCrear() {
    setPeriodoEditar(null);
    setModalPeriodoAbierto(true);
  }

  function abrirEditar(periodo: PeriodoAcademicoDto) {
    setPeriodoEditar(periodo);
    setModalPeriodoAbierto(true);
  }

  function manejarPeriodoGuardado(periodo: PeriodoAcademicoDto, fueCreacion: boolean) {
    setMensajeExito(
      fueCreacion
        ? `Periodo ${periodo.codigo} creado en estado Programado.`
        : `Periodo ${periodo.codigo} actualizado correctamente.`,
    );
    void cargarDatos();
  }

  function manejarPeriodoActivado(resultado: ResultadoActivacionPeriodoDto) {
    const detalleSaliente = resultado.periodoFinalizado
      ? ` y ${resultado.periodoFinalizado.codigo} pasó a Finalizado`
      : "";
    setMensajeExito(
      `El periodo ${resultado.periodoActivado.codigo} fue activado como Vigente${detalleSaliente}.`,
    );
    void cargarDatos();
  }

  async function confirmarEliminacion() {
    if (!periodoEliminar) return;

    setEliminando(true);
    setErrorEliminar(null);
    try {
      await eliminarPeriodoAcademico(periodoEliminar.id, periodoEliminar.version);
      const codigoEliminado = periodoEliminar.codigo;
      setPeriodoEliminar(null);
      setMensajeExito(`Periodo programado ${codigoEliminado} eliminado correctamente.`);
      void cargarDatos();
    } catch (error) {
      setErrorEliminar(error);
    } finally {
      setEliminando(false);
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <AdministracionSubnav />
        <button
          type="button"
          onClick={() => void cargarDatos()}
          disabled={cargando}
          className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-medium text-[#475569] shadow-2xs transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60"
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
          Actualizar
        </button>
      </div>

      {/* Encabezado de página */}
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
            Calendario Académico Institucional
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Administra la secuencia de periodos académicos, extensiones auditadas de fechas y
            activación manual del ciclo vigente.
          </p>
        </div>

        <PermissionGate permission="calendario:gestionar">
          <button
            type="button"
            onClick={abrirCrear}
            className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
          >
            <Plus className="h-4 w-4" />
            Nuevo periodo
          </button>
        </PermissionGate>
      </div>

      {mensajeExito && (
        <div
          role="status"
          className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]"
        >
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
            <span className="font-medium">{mensajeExito}</span>
          </div>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold underline-offset-2 hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <ProblemAlert
        error={humanizarErrorServidor(errorCarga, MAPA_NOMBRES_VACIO)}
        ocultarMetadatosTecnicos
        onDismiss={() => setErrorCarga(null)}
      />

      {esSoloLectura && (
        <div
          role="status"
          className="flex items-center gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-sm text-[#1E40AF]"
        >
          <Lock className="h-4 w-4 shrink-0 text-[#2563EB]" />
          <span>
            Estás consultando el calendario académico en modo solo lectura. No tienes permisos para
            crear, modificar ni activar periodos.
          </span>
        </div>
      )}

      {/* Alerta preventiva operativa arriba de los KPIs */}
      {puedeActivarPeriodo &&
        estadoActivacion?.requiereAlertaPreventiva &&
        estadoActivacion.siguientePeriodoProgramado && (
          <div
            role="alert"
            className="flex flex-col gap-4 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] px-5 py-4 sm:flex-row sm:items-center sm:justify-between"
          >
            <div className="flex items-start gap-3">
              <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
              <div>
                <h2 className="font-display text-sm font-semibold text-[#92400E]">
                  Alerta preventiva · Periodo {estadoActivacion.siguientePeriodoProgramado.codigo}
                </h2>
                <p className="mt-0.5 text-xs leading-relaxed text-[#92400E]">
                  El periodo programado{" "}
                  <strong className="tabular-nums">
                    {estadoActivacion.siguientePeriodoProgramado.codigo}
                  </strong>{" "}
                  (inicio{" "}
                  <span className="tabular-nums">
                    {estadoActivacion.siguientePeriodoProgramado.fechaInicio}
                  </span>
                  ) alcanzó su fecha de inicio{" "}
                  {estadoActivacion.diasTranscurridosDesdeFechaInicio > 0
                    ? `hace ${estadoActivacion.diasTranscurridosDesdeFechaInicio} día(s)`
                    : "hoy"}{" "}
                  y aún no ha sido activado manualmente.
                </p>
              </div>
            </div>

            <button
              type="button"
              onClick={() => setPeriodoActivar(estadoActivacion.siguientePeriodoProgramado)}
              className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#FDE68A] bg-white px-4 py-2 text-xs font-semibold text-[#92400E] shadow-2xs transition-colors hover:bg-[#FFFBEB]"
            >
              <span>Activar {estadoActivacion.siguientePeriodoProgramado.codigo} ahora</span>
              <ArrowRight className="h-3.5 w-3.5" />
            </button>
          </div>
        )}

      {/* 3 Tarjetas KPI */}
      {cargando ? (
        <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
          <Skeleton className="h-32 rounded-xl" />
          <Skeleton className="h-32 rounded-xl" />
          <Skeleton className="h-32 rounded-xl" />
        </div>
      ) : (
        <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
          <KpiCard
            label="Periodo vigente actual"
            value={periodoVigente ? periodoVigente.codigo : "Sin definir"}
            accentColor="emerald"
            footer={
              <span className="text-[#475569] tabular-nums">
                {periodoVigente
                  ? `${periodoVigente.nombre} · ${formatearFechaCorta(periodoVigente.fechaInicio)} – ${formatearFechaCorta(periodoVigente.fechaFin)}`
                  : "Ningún periodo se encuentra activo actualmente"}
              </span>
            }
          />

          <KpiCard
            label="Siguiente programado"
            value={siguienteProgramado ? siguienteProgramado.codigo : "Ninguno"}
            accentColor="orange"
            footer={
              <span className="text-[#475569] tabular-nums">
                {siguienteProgramado
                  ? `Orden #${siguienteProgramado.ordenSecuencia} · Inicio ${formatearFechaCorta(siguienteProgramado.fechaInicio)} (solapamiento permitido)`
                  : "Registra el próximo periodo académico para planificar convocatorias"}
              </span>
            }
          />

          <KpiCard
            label="Periodos registrados"
            value={String(periodos.length)}
            accentColor="slate"
            footer={
              <span className="text-[#475569] tabular-nums">
                {conteos.finalizados} finalizado(s) · {conteos.vigentes} vigente ·{" "}
                {conteos.programados} programado(s)
              </span>
            }
          />
        </div>
      )}

      {/* Tabla de secuencia de periodos */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2.5">
            <h2 className="font-display text-base font-semibold text-[#0F172A]">
              Secuencia de Periodos Académicos
            </h2>
            <span className="rounded-full bg-[#F1F5F9] px-2.5 py-0.5 text-xs font-medium text-[#475569] tabular-nums">
              {periodosFiltrados.length}{" "}
              {periodosFiltrados.length === 1 ? "periodo" : "periodos"}
            </span>
          </div>

          <div
            className="flex flex-wrap items-center gap-1.5"
            role="group"
            aria-label="Filtrar periodos por estado"
          >
            {FILTROS_ESTADO.map((filtro) => {
              const activo = filtroEstado === filtro.valor;
              return (
                <button
                  key={filtro.valor}
                  type="button"
                  onClick={() => setFiltroEstado(filtro.valor)}
                  className={`rounded-full border px-3 py-1 text-xs font-medium transition-colors ${
                    activo
                      ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                      : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                  }`}
                >
                  {filtro.etiqueta}
                </button>
              );
            })}
          </div>
        </div>

        {cargando ? (
          <div className="space-y-3 p-5">
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
          </div>
        ) : periodosFiltrados.length === 0 && Boolean(errorCarga) ? null : periodosFiltrados.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<CalendarDays className="h-5 w-5" />}
              title={
                periodos.length === 0
                  ? "Aún no hay periodos académicos registrados"
                  : "No hay periodos con el estado seleccionado"
              }
              description={
                periodos.length === 0
                  ? "Crea el primer periodo académico para habilitar convocatorias, costos y renovaciones."
                  : "Prueba seleccionando otro filtro de estado para consultar la secuencia completa."
              }
              action={
                periodos.length === 0 ? (
                  <PermissionGate permission="calendario:gestionar">
                    <button
                      type="button"
                      onClick={abrirCrear}
                      className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white hover:bg-[#EA580C]"
                    >
                      <CalendarPlus className="h-4 w-4" />
                      Crear primer periodo
                    </button>
                  </PermissionGate>
                ) : (
                  <button
                    type="button"
                    onClick={() => setFiltroEstado("TODOS")}
                    className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
                  >
                    Ver todos los periodos
                  </button>
                )
              }
            />
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full border-collapse text-left">
              <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC]">
                <tr>
                  <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Orden
                  </th>
                  <th className="min-w-44 px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Código &amp; Nombre
                  </th>
                  <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Rango de fechas (Inicio — Fin)
                  </th>
                  <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Estado
                  </th>
                  <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Última extensión
                  </th>
                  <th className="px-5 py-3 text-right text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    Acciones
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#F1F5F9]">
                {periodosFiltrados.map((periodo) => {
                  const esSiguienteActivable =
                    puedeActivarPeriodo &&
                    estadoActivacion?.siguientePeriodoProgramado?.id === periodo.id;

                  return (
                    <tr
                      key={periodo.id}
                      className="bg-white transition-colors hover:bg-[#F8FAFC]"
                    >
                      <td className="px-5 py-3.5 text-sm font-medium text-[#475569] tabular-nums">
                        #{periodo.ordenSecuencia}
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="flex flex-col">
                          <span className="text-sm font-semibold text-[#0F172A] tabular-nums">
                            {periodo.codigo}
                          </span>
                          <span className="text-xs text-[#475569]">{periodo.nombre}</span>
                        </div>
                      </td>
                      <td className="px-5 py-3.5 text-sm text-[#475569] tabular-nums">
                        {formatearFechaCorta(periodo.fechaInicio)} —{" "}
                        {formatearFechaCorta(periodo.fechaFin)}
                      </td>
                      <td className="px-5 py-3.5">
                        {periodo.estado === "FINALIZADO" && (
                          <Badge variant="neutral">Finalizado</Badge>
                        )}
                        {periodo.estado === "VIGENTE" && (
                          <div className="flex flex-wrap items-center gap-1.5">
                            <Badge variant="success" dot>
                              Vigente
                            </Badge>
                            {periodo.esActual && <Badge variant="primary">Actual</Badge>}
                          </div>
                        )}
                        {periodo.estado === "PROGRAMADO" && (
                          <Badge variant="info" dot>
                            Programado
                          </Badge>
                        )}
                      </td>
                      <td className="max-w-xs px-5 py-3.5 text-xs text-[#475569]">
                        {periodo.motivoUltimaExtension ? (
                          <span className="line-clamp-2 text-[#0F172A]">
                            {periodo.motivoUltimaExtension}
                          </span>
                        ) : (
                          <span className="text-[#94A3B8]">—</span>
                        )}
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        {periodo.estado === "FINALIZADO" && (
                          <span className="inline-flex items-center gap-1.5 text-xs font-medium text-[#64748B]">
                            <Lock className="h-3.5 w-3.5" />
                            Histórico inmutable
                          </span>
                        )}

                        {periodo.estado === "VIGENTE" && (
                          <PermissionGate
                            permission="calendario:gestionar"
                            fallback={<span className="text-xs text-[#94A3B8]">Solo lectura</span>}
                          >
                            <button
                              type="button"
                              onClick={() => abrirEditar(periodo)}
                              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                            >
                              <CalendarRange className="h-3.5 w-3.5 text-[#475569]" />
                              Extender fecha fin
                            </button>
                          </PermissionGate>
                        )}

                        {periodo.estado === "PROGRAMADO" &&
                          (!puedeGestionarCalendario && !esSiguienteActivable ? (
                            <span className="text-xs text-[#94A3B8]">Solo lectura</span>
                          ) : (
                            <div className="inline-flex flex-wrap items-center justify-end gap-1.5">
                              {puedeGestionarCalendario && (
                                <button
                                  type="button"
                                  onClick={() => abrirEditar(periodo)}
                                  className="rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                                >
                                  Editar
                                </button>
                              )}

                              {esSiguienteActivable && (
                                <button
                                  type="button"
                                  onClick={() => setPeriodoActivar(periodo)}
                                  className="rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1.5 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                                >
                                  Activar como vigente
                                </button>
                              )}

                              {puedeGestionarCalendario && (
                                <button
                                  type="button"
                                  onClick={() => {
                                    setErrorEliminar(null);
                                    setPeriodoEliminar(periodo);
                                  }}
                                  className="rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#B91C1C] transition-colors hover:border-[#FECACA] hover:bg-[#FEE2E2]"
                                >
                                  Eliminar
                                </button>
                              )}
                            </div>
                          ))}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Modales */}
      <PeriodoModal
        open={modalPeriodoAbierto}
        onClose={() => setModalPeriodoAbierto(false)}
        periodoEditar={periodoEditar}
        siguienteOrdenSugerido={siguienteOrdenSugerido}
        onGuardado={manejarPeriodoGuardado}
      />

      <ActivarPeriodoModal
        open={periodoActivar !== null}
        onClose={() => setPeriodoActivar(null)}
        periodoEntrante={periodoActivar}
        periodoSaliente={periodoVigente}
        onActivado={manejarPeriodoActivado}
      />

      <Modal
        open={periodoEliminar !== null}
        onClose={eliminando ? () => undefined : () => setPeriodoEliminar(null)}
        title={`Eliminar periodo ${periodoEliminar?.codigo ?? ""}`}
        subtitle="Solo es posible eliminar periodos en estado Programado que no tengan convocatorias, becas ni trámites asociados."
        eyebrow="Confirmar eliminación"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setPeriodoEliminar(null)}
              disabled={eliminando}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarEliminacion()}
              disabled={eliminando}
              className="rounded-lg bg-[#DC2626] px-4 py-2 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {eliminando ? "Eliminando..." : "Eliminar periodo"}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert
            error={humanizarErrorServidor(errorEliminar, MAPA_NOMBRES_VACIO)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorEliminar(null)}
          />
          <p className="text-sm text-[#475569]">
            ¿Estás seguro de que deseas eliminar el periodo{" "}
            <strong className="text-[#0F172A]">
              {periodoEliminar?.codigo} ({periodoEliminar?.nombre})
            </strong>
            ? Esta acción no se puede deshacer.
          </p>
        </div>
      </Modal>
    </div>
  );
}
