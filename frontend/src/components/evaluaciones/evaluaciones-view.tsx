"use client";

import { referenciaVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import {
  CheckCircle2,
  ClipboardCheck,
  EyeOff,
  FileCheck2,
  Filter,
  RefreshCw,
  ShieldAlert,
  Users,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { esAsignacionHabilitadaParaDeclararConflicto } from "@/components/conflictos-interes/conflictos-utils";
import { DeclararConflictoModal } from "@/components/conflictos-interes/declarar-conflicto-modal";
import { DetalleConflictoDrawer } from "@/components/conflictos-interes/detalle-conflicto-drawer";
import {
  etiquetaEstadoAsignacion,
  etiquetaEstadoEvaluacion,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { EvaluacionSubnav } from "@/components/evaluacion/evaluacion-subnav";
import { CalificacionDrawer } from "@/components/evaluaciones/calificacion-drawer";
import { CoevaluadoresPanel } from "@/components/evaluaciones/coevaluadores-panel";
import {
  badgeEstadoAsignacion,
  badgeEstadoEvaluacion,
  formatearPuntaje,
  type ObjetivoCalificacion,
} from "@/components/evaluaciones/evaluaciones-utils";
import { SupervisionEvaluacionesPanel } from "@/components/evaluaciones/supervision-evaluaciones-panel";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerMisAsignaciones } from "@/lib/api/ms-pos/asignaciones.service";
import { cargarConvocatoriasAuxiliares } from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import { obtenerMisEvaluaciones } from "@/lib/api/ms-pos/evaluaciones.service";
import type {
  ConflictoInteresDto,
  ConvocatoriaAuxiliarOption,
  EvaluacionDto,
  MiAsignacionDto,
  ResumenMiEvaluacionDto,
  RolConflicto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora } from "@/lib/api/ms-prg/formatters";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

const PERMISO_CALIFICAR = "evaluaciones:calificar";
const PERMISO_SUPERVISAR = "comites:gestionar";
const PERMISO_CONFLICTOS = "conflictos_interes:gestionar";
const PERMISOS_ACCESO_RUBRICAS = ["rubricas:gestionar", "evaluaciones:calificar"] as const;
const PERMISOS_ACCESO_COMITES = ["comites:gestionar", "asignaciones:autorizar_excepcion"] as const;
const TAMANO_PAGINA = 10;
const ESTADOS_ASIGNACION_FILTRO = [
  "PENDIENTE",
  "EN_PROGRESO",
  "COMPLETADA",
  "REASIGNADA_POR_CONFLICTO",
] as const;
const ESTADOS_EVALUACION_FILTRO = [
  "BORRADOR",
  "ENVIADA_DEFINITIVA",
  "INVALIDADA_POR_CONFLICTO",
] as const;

export interface EvaluacionesViewProps {
  initialAsignacionId?: string;
  initialPostulacionId?: string;
}

export function EvaluacionesView({
  initialAsignacionId,
  initialPostulacionId,
}: EvaluacionesViewProps) {
  const { data: session, status } = useSession();
  const permissions = session?.user?.permissions ?? [];
  const usuarioActualId = session?.user?.id ?? null;
  const puedeCalificar = tienePermiso(permissions, PERMISO_CALIFICAR);
  const puedeSupervisar = tienePermiso(permissions, PERMISO_SUPERVISAR);
  const puedeAccederRubricas = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_RUBRICAS);
  const puedeAccederComites = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_COMITES);
  const puedeAccederConflictos = tienePermiso(permissions, PERMISO_CONFLICTOS);

  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAuxiliarOption[]>([]);
  const [pestanaActiva, setPestanaActiva] = useState<"asignaciones" | "evaluaciones">(
    "asignaciones",
  );

  // Estado bandeja Mis Asignaciones
  const [filtroEstadoAsignacion, setFiltroEstadoAsignacion] = useState("");
  const [paginaAsignaciones, setPaginaAsignaciones] = useState(1);
  const [asignaciones, setAsignaciones] = useState<MiAsignacionDto[]>([]);
  const [totalAsignaciones, setTotalAsignaciones] = useState(0);
  const [cargandoAsignaciones, setCargandoAsignaciones] = useState(false);
  const [errorAsignaciones, setErrorAsignaciones] = useState<unknown>(null);

  // Estado bandeja Mis Evaluaciones
  const [filtroEstadoEvaluacion, setFiltroEstadoEvaluacion] = useState("");
  const [paginaEvaluaciones, setPaginaEvaluaciones] = useState(1);
  const [evaluaciones, setEvaluaciones] = useState<ResumenMiEvaluacionDto[]>([]);
  const [totalEvaluaciones, setTotalEvaluaciones] = useState(0);
  const [cargandoEvaluaciones, setCargandoEvaluaciones] = useState(false);
  const [errorEvaluaciones, setErrorEvaluaciones] = useState<unknown>(null);

  // Drawer calificación, coevaluadores y conflictos de interés
  const [objetivoDrawer, setObjetivoDrawer] = useState<ObjetivoCalificacion | null>(null);
  const [coevaluadoresTarget, setCoevaluadoresTarget] = useState<{
    postulacionId: string;
    convocatoriaId?: string;
  } | null>(null);
  const [declararConflictoTarget, setDeclararConflictoTarget] = useState<{
    postulacionId: string;
    rolDeclarante: RolConflicto;
    convocatoriaId?: string;
  } | null>(null);
  const [verConflictoTarget, setVerConflictoTarget] = useState<{
    postulacionId: string;
    convocatoriaId?: string;
  } | null>(null);
  const [avisoGlobal, setAvisoGlobal] = useState<string | null>(null);
  const asignacionInicialAbiertaRef = useRef(false);

  const convocatoriasPorId = useMemo(
    () => new Map(convocatorias.map((c) => [c.id, c])),
    [convocatorias],
  );

  const obtenerEtiquetaConvocatoria = useCallback(
    (convocatoriaId?: string): string => {
      if (!convocatoriaId) return "—";
      const conv = convocatoriasPorId.get(convocatoriaId);
      return conv ? `${conv.codigo} — ${conv.nombre}` : referenciaVisible(convocatoriaId, "Convocatoria");
    },
    [convocatoriasPorId],
  );

  // Carga auxiliar best-effort de convocatorias (degrada silenciosamente sin errores si falta convocatorias:leer)
  useEffect(() => {
    if (!puedeCalificar && !puedeSupervisar) return;
    let cancelado = false;
    cargarConvocatoriasAuxiliares()
      .then((lista) => {
        if (!cancelado) {
          setConvocatorias(lista);
        }
      })
      .catch(() => {
        // Silencioso por degradación limpia
      });
    return () => {
      cancelado = true;
    };
  }, [puedeCalificar, puedeSupervisar]);

  const cargarMisAsignaciones = useCallback(async () => {
    if (!puedeCalificar) return;
    setCargandoAsignaciones(true);
    setErrorAsignaciones(null);
    try {
      const pagina = await obtenerMisAsignaciones({
        estado: filtroEstadoAsignacion || undefined,
        pagina: paginaAsignaciones,
        tamano: TAMANO_PAGINA,
      });
      setAsignaciones(pagina.items);
      setTotalAsignaciones(pagina.total);
    } catch (err) {
      setErrorAsignaciones(err);
    } finally {
      setCargandoAsignaciones(false);
    }
  }, [puedeCalificar, filtroEstadoAsignacion, paginaAsignaciones]);

  const cargarMisEvaluaciones = useCallback(async () => {
    if (!puedeCalificar) return;
    setCargandoEvaluaciones(true);
    setErrorEvaluaciones(null);
    try {
      const pagina = await obtenerMisEvaluaciones({
        estado: filtroEstadoEvaluacion || undefined,
        pagina: paginaEvaluaciones,
        tamano: TAMANO_PAGINA,
      });
      setEvaluaciones(pagina.items);
      setTotalEvaluaciones(pagina.total);
    } catch (err) {
      setErrorEvaluaciones(err);
    } finally {
      setCargandoEvaluaciones(false);
    }
  }, [puedeCalificar, filtroEstadoEvaluacion, paginaEvaluaciones]);

  useEffect(() => {
    if (puedeCalificar) {
      void cargarMisAsignaciones();
    }
  }, [puedeCalificar, cargarMisAsignaciones]);

  useEffect(() => {
    if (puedeCalificar) {
      void cargarMisEvaluaciones();
    }
  }, [puedeCalificar, cargarMisEvaluaciones]);

  // Apertura inicial opcional por query param ?asignacionId=...
  useEffect(() => {
    if (
      !puedeCalificar ||
      !initialAsignacionId ||
      !esGuidValido(initialAsignacionId) ||
      asignacionInicialAbiertaRef.current
    ) {
      return;
    }

    const coincidencia = asignaciones.find(
      (a) => a.asignacionEvaluacionId.toLowerCase() === initialAsignacionId.toLowerCase(),
    );
    if (coincidencia) {
      asignacionInicialAbiertaRef.current = true;
      setObjetivoDrawer({
        asignacionEvaluacionId: coincidencia.asignacionEvaluacionId,
        postulacionId: coincidencia.postulacionId,
        convocatoriaId: coincidencia.convocatoriaId,
        rubricaEvaluacionId: coincidencia.rubricaEvaluacionId,
        estadoAsignacion: coincidencia.estado,
        fechaLimiteEvaluacion: coincidencia.fechaLimiteEvaluacion,
      });
    }
  }, [puedeCalificar, initialAsignacionId, asignaciones]);

  const refrescarBandejas = useCallback(() => {
    void cargarMisAsignaciones();
    void cargarMisEvaluaciones();
  }, [cargarMisAsignaciones, cargarMisEvaluaciones]);

  const manejarEvaluacionActualizada = useCallback(
    (actualizada: EvaluacionDto) => {
      setAvisoGlobal(
        actualizada.estado === "ENVIADA_DEFINITIVA"
          ? "Evaluación Definitiva registrada y bandejas actualizadas."
          : "Borrador de evaluación guardado y bandejas actualizadas.",
      );
      refrescarBandejas();
    },
    [refrescarBandejas],
  );

  const manejarConflictoDeclarado = useCallback(
    (registrado: ConflictoInteresDto) => {
      if (registrado.rolDeclarante === "EVALUADOR") {
        setAvisoGlobal(
          `Conflicto de Interés registrado de manera irreversible para la postulación (${referenciaVisible(registrado.postulacionId, "Postulación")}). Tu asignación pasó a ${etiquetaEstadoAsignacion("REASIGNADA_POR_CONFLICTO").toLowerCase()} y las bandejas fueron actualizadas.`,
        );
        setObjetivoDrawer((prev) =>
          prev && prev.postulacionId.toLowerCase() === registrado.postulacionId.toLowerCase()
            ? { ...prev, estadoAsignacion: "REASIGNADA_POR_CONFLICTO" }
            : prev,
        );
        refrescarBandejas();
        return;
      }

      setAvisoGlobal(
        `Conflicto de Interés registrado de manera irreversible para la postulación (${referenciaVisible(registrado.postulacionId, "Postulación")}). Quedó pendiente de asignación de Autoridad Delegada.`,
      );
    },
    [refrescarBandejas],
  );

  const pendientesOEnProgreso = useMemo(
    () =>
      asignaciones.filter((a) => a.estado === "PENDIENTE" || a.estado === "EN_PROGRESO").length,
    [asignaciones],
  );
  const borradoresEnPagina = useMemo(
    () => evaluaciones.filter((e) => e.estado === "BORRADOR").length,
    [evaluaciones],
  );
  const definitivasEnPagina = useMemo(
    () => evaluaciones.filter((e) => e.estado === "ENVIADA_DEFINITIVA").length,
    [evaluaciones],
  );

  return (
    <div className="space-y-6">
      {/* Encabezado de página */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h1 className="mt-1 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Evaluaciones de Postulaciones
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Califica postulaciones asignadas bajo evaluación ciega, gestiona borradores y envíos
            definitivos, consulta coevaluadores tras el cierre y supervisa evaluaciones por
            postulación.
          </p>
        </div>

        {puedeCalificar && (
          <button
            type="button"
            onClick={refrescarBandejas}
            disabled={cargandoAsignaciones || cargandoEvaluaciones}
            className="inline-flex items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 text-[#F97316] ${
                cargandoAsignaciones || cargandoEvaluaciones ? "animate-spin" : ""
              }`}
            />
            Actualizar bandejas
          </button>
        )}
      </div>

      <EvaluacionSubnav />

      {/* Aviso informativo si no posee ningún permiso del módulo */}
      {status !== "loading" && !puedeCalificar && !puedeSupervisar && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-sm text-[#92400E]"
        >
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
          <div className="space-y-2">
            <p className="font-semibold">Acceso restringido a Evaluaciones</p>
            <p className="text-xs leading-relaxed">
              Tu cuenta no cuenta actualmente con permisos habilitados para calificar asignaciones
              de evaluación ni para supervisar evaluaciones de postulaciones.
            </p>
            <div className="flex flex-wrap gap-2 pt-1">
              {puedeAccederRubricas && (
                <Link
                  href="/rubricas"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Rúbricas de Evaluación
                </Link>
              )}
              {puedeAccederComites && (
                <Link
                  href="/comites"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Comités y Asignaciones
                </Link>
              )}
              {puedeAccederConflictos && (
                <Link
                  href="/conflictos-interes"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Conflictos de Interés
                </Link>
              )}
            </div>
          </div>
        </div>
      )}

      {avisoGlobal && (
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2 font-medium">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            {avisoGlobal}
          </span>
          <button
            type="button"
            onClick={() => setAvisoGlobal(null)}
            className="text-xs font-semibold text-[#166534] hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      {/* Bloque Evaluador (PBAC: evaluaciones:calificar) */}
      <PermissionGate permission={PERMISO_CALIFICAR}>
        <div className="space-y-6">
          {/* Banner Evaluación Ciega */}
          <div
            role="status"
            className="flex items-start gap-3 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4 text-xs text-[#9A3412]"
          >
            <span className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-white text-[#EA580C] shadow-2xs">
              <EyeOff className="h-4 w-4" />
            </span>
            <div className="space-y-0.5">
              <p className="font-display text-sm font-bold text-[#9A3412]">
                Evaluación Ciega activa
              </p>
              <p className="leading-relaxed">
                Para resguardar la imparcialidad del Comité Evaluador, en tus bandejas se omite el
                nombre, documento de identidad e información socioeconómica del postulante, así como
                la identidad de tus coevaluadores.
              </p>
            </div>
          </div>

          {/* Indicadores KPI */}
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard
              label="Mis Asignaciones"
              value={String(totalAsignaciones)}
              unit={totalAsignaciones === 1 ? "asignación" : "asignaciones"}
              accentColor="orange"
              footer={
                <span className="text-[#64748B]">
                  {filtroEstadoAsignacion ? "Filtradas por estado" : "Total en bandeja"}
                </span>
              }
            />
            <KpiCard
              label="Pendientes / En progreso"
              value={String(pendientesOEnProgreso)}
              unit="en página"
              accentColor="amber"
              footer={<span className="text-[#64748B]">Asignaciones abiertas por calificar</span>}
            />
            <KpiCard
              label="Evaluaciones en Borrador"
              value={String(borradoresEnPagina)}
              unit="en página"
              accentColor="blue"
              footer={
                <span className="text-[#64748B]">
                  {totalEvaluaciones}{" "}
                  {totalEvaluaciones === 1 ? "evaluación registrada" : "evaluaciones registradas"}
                </span>
              }
            />
            <KpiCard
              label="Evaluaciones Definitivas"
              value={String(definitivasEnPagina)}
              unit="en página"
              accentColor="emerald"
              footer={<span className="text-[#64748B]">Enviadas con puntaje oficial</span>}
            />
          </div>

          {/* Contenedor de bandejas del evaluador */}
          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 md:flex-row md:items-center md:justify-between">
              <div className="inline-flex rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-1 text-xs">
                <button
                  type="button"
                  onClick={() => setPestanaActiva("asignaciones")}
                  className={`inline-flex items-center gap-2 rounded-md px-3.5 py-1.5 font-semibold transition-colors ${
                    pestanaActiva === "asignaciones"
                      ? "bg-white text-[#EA580C] shadow-2xs"
                      : "text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  <ClipboardCheck className="h-3.5 w-3.5" />
                  <span>Mis Asignaciones</span>
                  <Badge variant={pestanaActiva === "asignaciones" ? "primary" : "neutral"}>
                    {totalAsignaciones}
                  </Badge>
                </button>
                <button
                  type="button"
                  onClick={() => setPestanaActiva("evaluaciones")}
                  className={`inline-flex items-center gap-2 rounded-md px-3.5 py-1.5 font-semibold transition-colors ${
                    pestanaActiva === "evaluaciones"
                      ? "bg-white text-[#EA580C] shadow-2xs"
                      : "text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  <FileCheck2 className="h-3.5 w-3.5" />
                  <span>Mis Evaluaciones</span>
                  <Badge variant={pestanaActiva === "evaluaciones" ? "primary" : "neutral"}>
                    {totalEvaluaciones}
                  </Badge>
                </button>
              </div>

              <div className="flex items-center gap-2">
                <Filter className="h-3.5 w-3.5 text-[#64748B]" />
                {pestanaActiva === "asignaciones" ? (
                  <select
                    aria-label="Filtrar Mis Asignaciones por estado"
                    value={filtroEstadoAsignacion}
                    onChange={(e) => {
                      setFiltroEstadoAsignacion(e.target.value);
                      setPaginaAsignaciones(1);
                    }}
                    className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
                  >
                    <option value="">Todos los estados</option>
                    {ESTADOS_ASIGNACION_FILTRO.map((estado) => (
                      <option key={estado} value={estado}>
                        {etiquetaEstadoAsignacion(estado)}
                      </option>
                    ))}
                  </select>
                ) : (
                  <select
                    aria-label="Filtrar Mis Evaluaciones por estado"
                    value={filtroEstadoEvaluacion}
                    onChange={(e) => {
                      setFiltroEstadoEvaluacion(e.target.value);
                      setPaginaEvaluaciones(1);
                    }}
                    className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
                  >
                    <option value="">Todos los estados</option>
                    {ESTADOS_EVALUACION_FILTRO.map((estado) => (
                      <option key={estado} value={estado}>
                        {etiquetaEstadoEvaluacion(estado)}
                      </option>
                    ))}
                  </select>
                )}
              </div>
            </div>

            {pestanaActiva === "asignaciones" ? (
              <div>
                {errorAsignaciones !== null && (
                  <div className="p-4">
                    <ProblemAlert
                      error={errorAsignaciones}
                      onDismiss={() => setErrorAsignaciones(null)}
                      ocultarMetadatosTecnicos
                    />
                  </div>
                )}

                {cargandoAsignaciones ? (
                  <div className="space-y-3 p-5">
                    <Skeleton className="h-12 w-full rounded-lg" />
                    <Skeleton className="h-12 w-full rounded-lg" />
                    <Skeleton className="h-12 w-full rounded-lg" />
                  </div>
                ) : asignaciones.length === 0 ? (
                  <div className="p-6">
                    <EmptyState
                      icon={<ClipboardCheck className="h-5 w-5 text-[#94A3B8]" />}
                      title="No se encontraron asignaciones de evaluación"
                      description={
                        filtroEstadoAsignacion
                          ? "No tienes asignaciones en el estado seleccionado. Prueba cambiando el filtro."
                          : "Aún no tienes postulaciones asignadas para evaluar."
                      }
                    />
                  </div>
                ) : (
                  <>
                    <div className="overflow-x-auto">
                      <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                        <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                          <tr>
                            <th className="px-5 py-3">Referencia de la postulación</th>
                            <th className="px-5 py-3">Convocatoria</th>
                            <th className="px-5 py-3">Estado</th>
                            <th className="px-5 py-3">Rúbrica</th>
                            <th className="px-5 py-3">Plazo de Evaluación</th>
                            <th className="px-5 py-3 text-right">Acciones</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-[#F1F5F9]">
                          {asignaciones.map((asig) => {
                            const badge = badgeEstadoAsignacion(asig.estado);
                            const esEditable =
                              asig.estado === "PENDIENTE" || asig.estado === "EN_PROGRESO";

                            return (
                              <tr
                                key={asig.asignacionEvaluacionId}
                                className="hover:bg-[#F8FAFC]/80"
                              >
                                <td className="px-5 py-3.5">
                                  <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#0F172A]">
                                    {referenciaVisible(asig.postulacionId, "Postulación")}
                                  </code>
                                  <p className="mt-0.5 text-[11px] text-[#94A3B8]">
                                    Asignada: {formatearFechaHora(asig.fechaAsignacion)}
                                  </p>
                                </td>
                                <td className="px-5 py-3.5 text-[#334155]">
                                  {obtenerEtiquetaConvocatoria(asig.convocatoriaId)}
                                </td>
                                <td className="px-5 py-3.5">
                                  <Badge variant={badge.variant} dot>
                                    {badge.label}
                                  </Badge>
                                </td>
                                <td className="px-5 py-3.5">
                                  {asig.rubricaEvaluacionId ? (
                                    <Badge variant="info">Disponible</Badge>
                                  ) : (
                                    <Badge variant="neutral">Pendiente de vincular</Badge>
                                  )}
                                </td>
                                <td className="px-5 py-3.5 font-medium text-[#0F172A]">
                                  {formatearFechaHora(asig.fechaLimiteEvaluacion)}
                                </td>
                                <td className="px-5 py-3.5 text-right">
                                  <div className="inline-flex flex-wrap items-center justify-end gap-2">
                                    <button
                                      type="button"
                                      onClick={() =>
                                        setObjetivoDrawer({
                                          asignacionEvaluacionId: asig.asignacionEvaluacionId,
                                          postulacionId: asig.postulacionId,
                                          convocatoriaId: asig.convocatoriaId,
                                          rubricaEvaluacionId: asig.rubricaEvaluacionId,
                                          estadoAsignacion: asig.estado,
                                          fechaLimiteEvaluacion: asig.fechaLimiteEvaluacion,
                                        })
                                      }
                                      className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors ${
                                        esEditable
                                          ? "bg-[#F97316] text-white shadow-2xs hover:bg-[#EA580C]"
                                          : "border border-[#E2E8F0] bg-white text-[#0F172A] hover:bg-[#F8FAFC]"
                                      }`}
                                    >
                                      {esEditable ? "Calificar" : "Ver evaluación"}
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() =>
                                        setCoevaluadoresTarget({
                                          postulacionId: asig.postulacionId,
                                          convocatoriaId: asig.convocatoriaId,
                                        })
                                      }
                                      className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                                    >
                                      <Users className="h-3.5 w-3.5" />
                                      Coevaluadores
                                    </button>
                                    {esAsignacionHabilitadaParaDeclararConflicto(asig.estado) && (
                                      <button
                                        type="button"
                                        onClick={() =>
                                          setDeclararConflictoTarget({
                                            postulacionId: asig.postulacionId,
                                            rolDeclarante: "EVALUADOR",
                                            convocatoriaId: asig.convocatoriaId,
                                          })
                                        }
                                        className="inline-flex items-center gap-1 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-2.5 py-1.5 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEE2E2]"
                                      >
                                        <ShieldAlert className="h-3.5 w-3.5" />
                                        Declarar conflicto
                                      </button>
                                    )}
                                    {asig.estado === "REASIGNADA_POR_CONFLICTO" && (
                                      <button
                                        type="button"
                                        onClick={() =>
                                          setVerConflictoTarget({
                                            postulacionId: asig.postulacionId,
                                            convocatoriaId: asig.convocatoriaId,
                                          })
                                        }
                                        className="inline-flex items-center gap-1 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1.5 text-xs font-semibold text-[#C2410C] transition-colors hover:bg-[#FFEDD5]"
                                      >
                                        <ShieldAlert className="h-3.5 w-3.5" />
                                        Ver conflicto
                                      </button>
                                    )}
                                  </div>
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>

                    <Pagination
                      pagina={paginaAsignaciones}
                      tamanoPagina={TAMANO_PAGINA}
                      totalRegistros={totalAsignaciones}
                      onChangePagina={setPaginaAsignaciones}
                      etiquetaEntidad="asignaciones"
                    />
                  </>
                )}
              </div>
            ) : (
              <div>
                {errorEvaluaciones !== null && (
                  <div className="p-4">
                    <ProblemAlert
                      error={errorEvaluaciones}
                      onDismiss={() => setErrorEvaluaciones(null)}
                      ocultarMetadatosTecnicos
                    />
                  </div>
                )}

                {cargandoEvaluaciones ? (
                  <div className="space-y-3 p-5">
                    <Skeleton className="h-12 w-full rounded-lg" />
                    <Skeleton className="h-12 w-full rounded-lg" />
                    <Skeleton className="h-12 w-full rounded-lg" />
                  </div>
                ) : evaluaciones.length === 0 ? (
                  <div className="p-6">
                    <EmptyState
                      icon={<FileCheck2 className="h-5 w-5 text-[#94A3B8]" />}
                      title="No se encontraron evaluaciones registradas"
                      description={
                        filtroEstadoEvaluacion
                          ? "No tienes evaluaciones en el estado seleccionado. Prueba cambiando el filtro."
                          : "Cuando guardes tu primer borrador o envíes una Evaluación Definitiva aparecerá listada aquí."
                      }
                    />
                  </div>
                ) : (
                  <>
                    <div className="overflow-x-auto">
                      <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                        <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                          <tr>
                            <th className="px-5 py-3">Referencia de la postulación</th>
                            <th className="px-5 py-3">Convocatoria</th>
                            <th className="px-5 py-3">Estado</th>
                            <th className="px-5 py-3 text-right">Criterios</th>
                            <th className="px-5 py-3 text-right">Puntaje ponderado</th>
                            <th className="px-5 py-3">Fechas</th>
                            <th className="px-5 py-3 text-right">Acciones</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-[#F1F5F9]">
                          {evaluaciones.map((ev) => {
                            const badge = badgeEstadoEvaluacion(ev.estado);
                            const esBorrador = ev.estado === "BORRADOR";

                            return (
                              <tr key={ev.evaluacionId} className="hover:bg-[#F8FAFC]/80">
                                <td className="px-5 py-3.5">
                                  <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#0F172A]">
                                    {referenciaVisible(ev.postulacionId, "Postulación")}
                                  </code>
                                </td>
                                <td className="px-5 py-3.5 text-[#334155]">
                                  {obtenerEtiquetaConvocatoria(ev.convocatoriaId)}
                                </td>
                                <td className="px-5 py-3.5">
                                  <Badge variant={badge.variant} dot>
                                    {badge.label}
                                  </Badge>
                                </td>
                                <td className="px-5 py-3.5 text-right font-semibold text-[#0F172A] tabular-nums">
                                  {ev.cantidadCriteriosCalificados}
                                </td>
                                <td className="px-5 py-3.5 text-right font-semibold tabular-nums">
                                  {ev.puntajeTotalPonderado !== null ? (
                                    <span className="text-[#0F172A]">
                                      {formatearPuntaje(ev.puntajeTotalPonderado)} / 100.00
                                    </span>
                                  ) : (
                                    <span className="font-normal text-[#94A3B8]">En borrador</span>
                                  )}
                                </td>
                                <td className="px-5 py-3.5 text-[#475569]">
                                  <p>Inicio: {formatearFechaHora(ev.fechaInicio)}</p>
                                  {ev.fechaEnvio && (
                                    <p className="text-[11px] text-[#10B981]">
                                      Envío: {formatearFechaHora(ev.fechaEnvio)}
                                    </p>
                                  )}
                                </td>
                                <td className="px-5 py-3.5 text-right">
                                  <div className="inline-flex flex-wrap items-center justify-end gap-2">
                                    <button
                                      type="button"
                                      onClick={() => {
                                        const asignacionAsociada = asignaciones.find(
                                          (a) =>
                                            a.asignacionEvaluacionId === ev.asignacionEvaluacionId,
                                        );
                                        setObjetivoDrawer({
                                          asignacionEvaluacionId: ev.asignacionEvaluacionId,
                                          postulacionId: ev.postulacionId,
                                          convocatoriaId: ev.convocatoriaId,
                                          rubricaEvaluacionId: ev.rubricaEvaluacionId,
                                          estadoAsignacion:
                                            ev.estado === "INVALIDADA_POR_CONFLICTO"
                                              ? "REASIGNADA_POR_CONFLICTO"
                                              : asignacionAsociada?.estado ??
                                                (ev.estado === "ENVIADA_DEFINITIVA"
                                                  ? "COMPLETADA"
                                                  : "EN_PROGRESO"),
                                          fechaLimiteEvaluacion:
                                            asignacionAsociada?.fechaLimiteEvaluacion,
                                        });
                                      }}
                                      className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors ${
                                        esBorrador
                                          ? "bg-[#F97316] text-white shadow-2xs hover:bg-[#EA580C]"
                                          : "border border-[#E2E8F0] bg-white text-[#0F172A] hover:bg-[#F8FAFC]"
                                      }`}
                                    >
                                      {esBorrador ? "Continuar borrador" : "Abrir evaluación"}
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() =>
                                        setCoevaluadoresTarget({
                                          postulacionId: ev.postulacionId,
                                          convocatoriaId: ev.convocatoriaId,
                                        })
                                      }
                                      className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                                    >
                                      <Users className="h-3.5 w-3.5" />
                                      Coevaluadores
                                    </button>
                                  </div>
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>

                    <Pagination
                      pagina={paginaEvaluaciones}
                      tamanoPagina={TAMANO_PAGINA}
                      totalRegistros={totalEvaluaciones}
                      onChangePagina={setPaginaEvaluaciones}
                      etiquetaEntidad="evaluaciones"
                    />
                  </>
                )}
              </div>
            )}
          </section>
        </div>
      </PermissionGate>

      {/* Bloque Supervisión (PBAC: comites:gestionar) */}
      <PermissionGate permission={PERMISO_SUPERVISAR}>
        <SupervisionEvaluacionesPanel
          initialPostulacionId={initialPostulacionId}
          convocatoriasPorId={convocatoriasPorId}
          onDeclararConflictoCoordinador={(postulacionId) =>
            setDeclararConflictoTarget({
              postulacionId,
              rolDeclarante: "COORDINADOR",
            })
          }
        />
      </PermissionGate>

      {/* Drawer de Calificación */}
      <CalificacionDrawer
        open={objetivoDrawer !== null}
        objetivo={objetivoDrawer}
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(objetivoDrawer?.convocatoriaId)}
        bloqueoCierreExterno={declararConflictoTarget !== null}
        onClose={() => setObjetivoDrawer(null)}
        onEvaluacionActualizada={manejarEvaluacionActualizada}
        onVerCoevaluadores={(postulacionId) =>
          setCoevaluadoresTarget({
            postulacionId,
            convocatoriaId: objetivoDrawer?.convocatoriaId,
          })
        }
        onDeclararConflicto={(objetivo) =>
          setDeclararConflictoTarget({
            postulacionId: objetivo.postulacionId,
            rolDeclarante: "EVALUADOR",
            convocatoriaId: objetivo.convocatoriaId,
          })
        }
      />

      {/* Modal de Coevaluadores Post-Cierre */}
      <CoevaluadoresPanel
        open={coevaluadoresTarget !== null}
        postulacionId={coevaluadoresTarget?.postulacionId ?? null}
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(coevaluadoresTarget?.convocatoriaId)}
        onClose={() => setCoevaluadoresTarget(null)}
      />

      {/* Modal Reutilizable de Declaración de Conflicto de Interés */}
      <DeclararConflictoModal
        open={declararConflictoTarget !== null}
        onClose={() => setDeclararConflictoTarget(null)}
        rolDeclarante={declararConflictoTarget?.rolDeclarante ?? "EVALUADOR"}
        postulacionIdInicial={declararConflictoTarget?.postulacionId ?? ""}
        postulacionBloqueada
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(declararConflictoTarget?.convocatoriaId)}
        onDeclarado={manejarConflictoDeclarado}
      />

      {/* Drawer de Consulta Bajo Demanda de Conflicto de Interés */}
      <DetalleConflictoDrawer
        open={verConflictoTarget !== null}
        onClose={() => setVerConflictoTarget(null)}
        postulacionId={verConflictoTarget?.postulacionId ?? null}
        usuarioActualId={usuarioActualId}
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(verConflictoTarget?.convocatoriaId)}
      />
    </div>
  );
}
