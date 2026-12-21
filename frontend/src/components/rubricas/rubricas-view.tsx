"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import {
  Check,
  CheckCircle2,
  ClipboardCheck,
  Copy,
  Edit3,
  History,
  Lock,
  Plus,
  RefreshCw,
  Search,
  Send,
  ShieldAlert,
  Trash2,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { EvaluacionSubnav } from "@/components/evaluacion/evaluacion-subnav";
import { ClonarRubricaModal } from "@/components/rubricas/clonar-rubrica-modal";
import { CrearRubricaModal } from "@/components/rubricas/crear-rubrica-modal";
import { CriterioModal } from "@/components/rubricas/criterio-modal";
import { PublicarRubricaModal } from "@/components/rubricas/publicar-rubrica-modal";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  cargarConvocatoriasAuxiliares,
  cargarProgramasAuxiliares,
} from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import {
  eliminarCriterioRubrica,
  obtenerRubricaPorId,
} from "@/lib/api/ms-pos/rubricas.service";
import type {
  ConvocatoriaAuxiliarOption,
  CriterioEvaluacionDto,
  ProgramaAuxiliarOption,
  RubricaDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora, truncarGuid } from "@/lib/api/ms-prg/formatters";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

const PERMISO_GESTIONAR_RUBRICAS = "rubricas:gestionar";
const PERMISOS_LECTURA_RUBRICA = ["rubricas:gestionar", "evaluaciones:calificar"] as const;
const PERMISOS_ACCESO_COMITES = ["comites:gestionar", "asignaciones:autorizar_excepcion"] as const;

export interface RubricasViewProps {
  initialRubricaId?: string;
}

function badgeEstadoRubrica(estado: string): { variant: BadgeVariant; label: string } {
  switch (estado) {
    case "PUBLICADA":
      return { variant: "success", label: "Publicada" };
    case "BLOQUEADA":
      return { variant: "dark", label: "Bloqueada" };
    default:
      return { variant: "warning", label: "Borrador" };
  }
}

function traducirMotivoBloqueo(motivo: string | null | undefined): string {
  switch (motivo) {
    case "INICIO_EVALUACION":
      return "Inicio de la etapa de evaluación";
    case "PRIMERA_CALIFICACION":
      return "Registro de la primera calificación";
    default:
      return motivo ?? "Bloqueo automático del proceso de evaluación";
  }
}

export function RubricasView({ initialRubricaId }: RubricasViewProps) {
  const { data: session } = useSession();
  const permissions = session?.user?.permissions ?? [];
  const puedeGestionarRubricas = tienePermiso(permissions, PERMISO_GESTIONAR_RUBRICAS);
  const puedeLeerRubrica = tieneAlgunPermiso(permissions, PERMISOS_LECTURA_RUBRICA);
  const esSoloLecturaPorPermiso = puedeLeerRubrica && !puedeGestionarRubricas;
  const puedeAccederComites = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_COMITES);

  const [programas, setProgramas] = useState<ProgramaAuxiliarOption[]>([]);
  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAuxiliarOption[]>([]);

  const [rubricaIdInput, setRubricaIdInput] = useState(initialRubricaId ?? "");
  const [filtroProgramaReciente, setFiltroProgramaReciente] = useState("");
  const [rubrica, setRubrica] = useState<RubricaDto | null>(null);
  const [historialReciente, setHistorialReciente] = useState<RubricaDto[]>([]);
  const [cargando, setCargando] = useState(false);
  const [errorBusqueda, setErrorBusqueda] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [copiadoTexto, setCopiadoTexto] = useState<string | null>(null);

  const [modalCrearAbierto, setModalCrearAbierto] = useState(false);
  const [modalCriterioAbierto, setModalCriterioAbierto] = useState(false);
  const [criterioEnEdicion, setCriterioEnEdicion] = useState<CriterioEvaluacionDto | null>(null);
  const [modalPublicarAbierto, setModalPublicarAbierto] = useState(false);
  const [modalClonarAbierto, setModalClonarAbierto] = useState(false);
  const [criterioEliminar, setCriterioEliminar] = useState<CriterioEvaluacionDto | null>(null);
  const [eliminandoCriterio, setEliminandoCriterio] = useState(false);
  const [errorEliminar, setErrorEliminar] = useState<unknown>(null);

  const programasPorId = useMemo(
    () => new Map(programas.map((p) => [p.id, p])),
    [programas],
  );
  const convocatoriasPorId = useMemo(
    () => new Map(convocatorias.map((c) => [c.id, c])),
    [convocatorias],
  );

  const registrarEnHistorial = useCallback((item: RubricaDto) => {
    setHistorialReciente((prev) => {
      const filtrados = prev.filter((r) => r.id !== item.id);
      return [item, ...filtrados].slice(0, 12);
    });
  }, []);

  const cargarRubrica = useCallback(
    async (id: string, limpiarMensaje = true) => {
      const limpio = id.trim();
      if (!esGuidValido(limpio)) {
        setErrorBusqueda("Ingresa un UUID válido de Rúbrica de Evaluación para consultar.");
        return;
      }

      setCargando(true);
      setErrorBusqueda(null);
      setErrorApi(null);
      if (limpiarMensaje) setMensajeExito(null);

      try {
        const data = await obtenerRubricaPorId(limpio);
        setRubrica(data);
        setRubricaIdInput(data.id);
        registrarEnHistorial(data);
      } catch (err) {
        setErrorApi(err);
      } finally {
        setCargando(false);
      }
    },
    [registrarEnHistorial],
  );

  useEffect(() => {
    if (!puedeGestionarRubricas) return;
    let cancelado = false;
    Promise.all([cargarProgramasAuxiliares(), cargarConvocatoriasAuxiliares()]).then(
      ([progs, convs]) => {
        if (cancelado) return;
        setProgramas(progs);
        setConvocatorias(convs);
      },
    );
    return () => {
      cancelado = true;
    };
  }, [puedeGestionarRubricas]);

  useEffect(() => {
    if (initialRubricaId && esGuidValido(initialRubricaId) && puedeLeerRubrica) {
      void cargarRubrica(initialRubricaId, false);
    }
  }, [initialRubricaId, puedeLeerRubrica, cargarRubrica]);

  function manejarBusquedaSubmit(event: FormEvent) {
    event.preventDefault();
    void cargarRubrica(rubricaIdInput);
  }

  function copiarValor(clave: string, valor: string) {
    if (typeof navigator !== "undefined" && navigator.clipboard) {
      void navigator.clipboard.writeText(valor);
      setCopiadoTexto(clave);
      setTimeout(() => setCopiadoTexto((actual) => (actual === clave ? null : actual)), 1800);
    }
  }

  function actualizarRubricaActiva(actualizada: RubricaDto, mensaje: string) {
    setRubrica(actualizada);
    setRubricaIdInput(actualizada.id);
    registrarEnHistorial(actualizada);
    setErrorApi(null);
    setMensajeExito(mensaje);
  }

  async function confirmarEliminarCriterio() {
    if (!rubrica || !criterioEliminar) return;
    setEliminandoCriterio(true);
    setErrorEliminar(null);
    try {
      const actualizada = await eliminarCriterioRubrica(rubrica.id, criterioEliminar.id);
      actualizarRubricaActiva(actualizada, `Criterio "${criterioEliminar.nombre}" eliminado.`);
      setCriterioEliminar(null);
    } catch (err) {
      setErrorEliminar(err);
    } finally {
      setEliminandoCriterio(false);
    }
  }

  const historialFiltrado = useMemo(() => {
    if (!filtroProgramaReciente) return historialReciente;
    return historialReciente.filter((r) => r.programaBecaId === filtroProgramaReciente);
  }, [historialReciente, filtroProgramaReciente]);

  const criteriosOrdenados = useMemo(
    () => (rubrica ? [...rubrica.criterios].sort((a, b) => a.orden - b.orden) : []),
    [rubrica],
  );

  const esBloqueada = Boolean(rubrica && (rubrica.soloLectura || rubrica.estado === "BLOQUEADA"));
  const esEditable = Boolean(rubrica && !rubrica.soloLectura && rubrica.estado !== "BLOQUEADA");
  const puedePublicar = Boolean(
    puedeGestionarRubricas && esEditable && rubrica?.estado === "BORRADOR",
  );
  const puedeClonar = Boolean(
    puedeGestionarRubricas &&
      rubrica &&
      (rubrica.estado === "PUBLICADA" || rubrica.estado === "BLOQUEADA"),
  );

  const sumaPesos = rubrica?.sumaPesos ?? 0;
  const diferenciaPara100 = rubrica?.diferenciaPara100 ?? 100;
  const sumaCompleta = Math.abs(sumaPesos - 100) < 0.0001;
  const sumaExcedida = sumaPesos > 100.0001;
  const porcentajeBarra = Math.min(100, Math.max(0, sumaPesos));

  const programaActual = rubrica ? programasPorId.get(rubrica.programaBecaId) : undefined;
  const convocatoriaActual = rubrica ? convocatoriasPorId.get(rubrica.convocatoriaId) : undefined;
  const badgeActual = rubrica ? badgeEstadoRubrica(rubrica.estado) : null;

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            Evaluación y Comité · RF-07
          </span>
          <h1 className="mt-1 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Rúbricas de Evaluación
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Configura criterios, valida la suma exacta de pesos (100.00%), publica para evaluación y
            clona plantillas hacia nuevas convocatorias.
          </p>
        </div>

        <PermissionGate permission={PERMISO_GESTIONAR_RUBRICAS}>
          <button
            type="button"
            onClick={() => setModalCrearAbierto(true)}
            className="inline-flex items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
          >
            <Plus className="h-4 w-4" />
            Nueva Rúbrica
          </button>
        </PermissionGate>
      </div>

      <EvaluacionSubnav />

      <PermissionGate
        anyOf={PERMISOS_LECTURA_RUBRICA}
        fallback={
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-sm text-[#92400E]"
          >
            <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
            <div className="space-y-2">
              <p className="font-semibold">Acceso restringido</p>
              <p className="text-xs leading-relaxed">
                Tu cuenta no dispone de los permisos habilitados para consultar ni administrar
                Rúbricas de Evaluación.
                {puedeAccederComites &&
                  " Si necesitas gestionar comités, asignaciones o excepciones, continúa en la pestaña Comités y Asignaciones."}
              </p>
              {puedeAccederComites && (
                <Link
                  href="/comites"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Comités y Asignaciones
                </Link>
              )}
            </div>
          </div>
        }
      >
        <div className="space-y-6">
          {esSoloLecturaPorPermiso && (
            <div className="flex items-center gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E40AF]">
              <ClipboardCheck className="h-4 w-4 shrink-0" />
              <span>
                <strong>Modo de solo lectura:</strong> puedes consultar los criterios, pesos
                porcentuales y escalas de la Rúbrica de Evaluación, sin acciones de edición ni
                publicación.
              </span>
            </div>
          )}

      {mensajeExito && (
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2 font-medium">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            {mensajeExito}
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold text-[#166534] hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      {/* Buscador por rubricaId y directorio reciente en memoria */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
        <form
          onSubmit={manejarBusquedaSubmit}
          className="flex flex-col gap-3 sm:flex-row sm:items-end"
        >
          <div className="flex-1">
            <label
              htmlFor="buscar-rubrica-id"
              className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
            >
              Consultar Rúbrica de Evaluación por identificador (UUID)
            </label>
            <div className="relative">
              <Search className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="buscar-rubrica-id"
                type="text"
                value={rubricaIdInput}
                onChange={(e) => {
                  setRubricaIdInput(e.target.value);
                  setErrorBusqueda(null);
                }}
                placeholder="Pega el UUID de la rúbrica (ej. 01966000-0000-7000-8000-000000000000)"
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-2 pr-3 pl-9 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
          </div>

          <button
            type="submit"
            disabled={cargando}
            className="inline-flex h-9.5 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-[#0F172A] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:opacity-60"
          >
            <Search className="h-4 w-4" />
            {cargando ? "Consultando..." : "Cargar Rúbrica"}
          </button>

          {rubrica && (
            <button
              type="button"
              onClick={() => void cargarRubrica(rubrica.id)}
              disabled={cargando}
              className="inline-flex h-9.5 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC]"
              title="Recargar rúbrica desde el servidor"
            >
              <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
              Actualizar
            </button>
          )}
        </form>

        {errorBusqueda && (
          <p className="mt-2 text-xs font-medium text-[#D97706]">{errorBusqueda}</p>
        )}

        {historialReciente.length > 0 && (
          <div className="mt-4 border-t border-[#F1F5F9] pt-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#475569]">
                <History className="h-3.5 w-3.5 text-[#F97316]" />
                Rúbricas recientes en esta sesión ({historialFiltrado.length})
              </span>

              {programas.length > 0 && (
                <select
                  aria-label="Filtrar rúbricas recientes por Programa de Beca"
                  value={filtroProgramaReciente}
                  onChange={(e) => setFiltroProgramaReciente(e.target.value)}
                  className="rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1 text-xs text-[#475569] focus:border-[#F97316] focus:outline-none"
                >
                  <option value="">Todos los programas</option>
                  {programas.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.codigo} — {p.nombre}
                    </option>
                  ))}
                </select>
              )}
            </div>

            <div className="mt-2.5 flex flex-wrap gap-2">
              {historialFiltrado.map((item) => {
                const activa = rubrica?.id === item.id;
                const prog = programasPorId.get(item.programaBecaId);
                const conv = convocatoriasPorId.get(item.convocatoriaId);
                const est = badgeEstadoRubrica(item.estado);
                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => void cargarRubrica(item.id)}
                    className={`flex items-center gap-2 rounded-lg border px-3 py-1.5 text-left text-xs transition-colors ${
                      activa
                        ? "border-[#FED7AA] bg-[#FFF7ED] text-[#9A3412]"
                        : "border-[#E2E8F0] bg-[#F8FAFC] text-[#334155] hover:border-[#CBD5E1] hover:bg-white"
                    }`}
                  >
                    <span className="max-w-[190px] truncate font-semibold">{item.nombre}</span>
                    <span className="text-[11px] text-[#64748B]">
                      {prog ? prog.codigo : truncarGuid(item.programaBecaId)} ·{" "}
                      {conv ? conv.codigo : truncarGuid(item.convocatoriaId)}
                    </span>
                    <Badge variant={est.variant}>{est.label}</Badge>
                  </button>
                );
              })}
            </div>
          </div>
        )}
      </section>

      <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

      {cargando && (
        <div className="space-y-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
          </div>
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      )}

      {!cargando && !rubrica && (
        <EmptyState
          icon={<ClipboardCheck className="h-6 w-6 text-[#F97316]" />}
          title="Ninguna Rúbrica de Evaluación cargada"
          description="Ingresa el UUID de una rúbrica existente para consultarla o crea una nueva rúbrica en estado Borrador asociada a un Programa de Beca y una Convocatoria."
          action={
            <PermissionGate permission={PERMISO_GESTIONAR_RUBRICAS}>
              <button
                type="button"
                onClick={() => setModalCrearAbierto(true)}
                className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
              >
                <Plus className="h-4 w-4" />
                Crear primera Rúbrica
              </button>
            </PermissionGate>
          }
        />
      )}

      {!cargando && rubrica && badgeActual && (
        <div className="space-y-6">
          {/* Banner de bloqueo HU 7.2 */}
          {esBloqueada && (
            <div
              role="status"
              className="flex flex-col gap-3 rounded-xl border border-[#CBD5E1] bg-[#0F172A] p-4 text-white sm:flex-row sm:items-center sm:justify-between"
            >
              <div className="flex items-start gap-3">
                <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-white/10 text-[#FDBA74]">
                  <Lock className="h-5 w-5" />
                </span>
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="font-display text-sm font-bold">
                      Rúbrica Bloqueada — Vista de Solo Lectura
                    </h2>
                    <Badge variant="warning">BLOQUEADA</Badge>
                  </div>
                  <p className="mt-1 text-xs text-[#CBD5E1]">
                    <strong>Motivo:</strong> {traducirMotivoBloqueo(rubrica.motivoBloqueo)} ·{" "}
                    <strong>Fecha de bloqueo:</strong> {formatearFechaHora(rubrica.fechaBloqueo)}
                  </p>
                  <p className="mt-0.5 text-[11px] text-[#94A3B8]">
                    Las modificaciones de criterios y publicación están deshabilitadas. Para un nuevo
                    ciclo, clona esta rúbrica hacia otra convocatoria.
                  </p>
                </div>
              </div>

              <PermissionGate permission={PERMISO_GESTIONAR_RUBRICAS}>
                <button
                  type="button"
                  onClick={() => setModalClonarAbierto(true)}
                  className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white transition-colors hover:bg-[#EA580C]"
                >
                  <Copy className="h-3.5 w-3.5" />
                  Clonar a nueva convocatoria
                </button>
              </PermissionGate>
            </div>
          )}

          {/* Encabezado de ficha de rúbrica */}
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
              <div className="space-y-2">
                <div className="flex flex-wrap items-center gap-2.5">
                  <h2 className="font-display text-xl font-bold text-[#0F172A]">{rubrica.nombre}</h2>
                  <Badge variant={badgeActual.variant} dot>
                    {badgeActual.label}
                  </Badge>
                  {rubrica.rubricaOrigenClonadaId && (
                    <button
                      type="button"
                      onClick={() => void cargarRubrica(rubrica.rubricaOrigenClonadaId ?? "")}
                      className="inline-flex items-center gap-1 rounded-full border border-[#DBEAFE] bg-[#EFF6FF] px-2.5 py-0.5 text-[11px] font-medium text-[#1E40AF] hover:bg-[#DBEAFE]"
                    >
                      <Copy className="h-3 w-3" />
                      Clonada de {truncarGuid(rubrica.rubricaOrigenClonadaId)}
                    </button>
                  )}
                </div>

                <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs text-[#475569]">
                  <span className="inline-flex items-center gap-1.5">
                    <strong className="text-[#0F172A]">ID Rúbrica:</strong>
                    <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[11px]">
                      {truncarGuid(rubrica.id)}
                    </code>
                    <button
                      type="button"
                      onClick={() => copiarValor("rubrica", rubrica.id)}
                      className="text-[#64748B] hover:text-[#EA580C]"
                      title="Copiar UUID completo de la rúbrica"
                    >
                      {copiadoTexto === "rubrica" ? (
                        <Check className="h-3.5 w-3.5 text-[#10B981]" />
                      ) : (
                        <Copy className="h-3.5 w-3.5" />
                      )}
                    </button>
                  </span>

                  <span>
                    <strong className="text-[#0F172A]">Programa de Beca:</strong>{" "}
                    {programaActual
                      ? `${programaActual.codigo} — ${programaActual.nombre}`
                      : truncarGuid(rubrica.programaBecaId)}
                  </span>

                  <span>
                    <strong className="text-[#0F172A]">Convocatoria:</strong>{" "}
                    {convocatoriaActual
                      ? `${convocatoriaActual.codigo} — ${convocatoriaActual.nombre}`
                      : truncarGuid(rubrica.convocatoriaId)}
                  </span>
                </div>
              </div>

              <PermissionGate permission={PERMISO_GESTIONAR_RUBRICAS}>
                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => {
                      setCriterioEnEdicion(null);
                      setModalCriterioAbierto(true);
                    }}
                    disabled={!esEditable}
                    title={
                      esEditable
                        ? "Agregar un nuevo criterio de evaluación"
                        : "Deshabilitado porque la rúbrica está bloqueada"
                    }
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <Plus className="h-3.5 w-3.5 text-[#F97316]" />
                    Agregar Criterio
                  </button>

                  <button
                    type="button"
                    onClick={() => setModalPublicarAbierto(true)}
                    disabled={!puedePublicar}
                    title={
                      puedePublicar
                        ? "Publicar rúbrica para la etapa de evaluación"
                        : "Solo las rúbricas en estado BORRADOR pueden publicarse"
                    }
                    className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <Send className="h-3.5 w-3.5" />
                    Publicar Rúbrica
                  </button>

                  <button
                    type="button"
                    onClick={() => setModalClonarAbierto(true)}
                    disabled={!puedeClonar}
                    title={
                      puedeClonar
                        ? "Clonar esta rúbrica hacia otra convocatoria"
                        : "Solo se puede clonar una rúbrica en estado PUBLICADA o BLOQUEADA"
                    }
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <Copy className="h-3.5 w-3.5 text-[#475569]" />
                    Clonar Rúbrica
                  </button>
                </div>
              </PermissionGate>
            </div>
          </section>

          {/* KPIs */}
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard
              label="Estado actual"
              value={badgeActual.label}
              accentColor={
                rubrica.estado === "PUBLICADA"
                  ? "emerald"
                  : rubrica.estado === "BLOQUEADA"
                    ? "slate"
                    : "amber"
              }
              footer={
                rubrica.fechaBloqueo ? (
                  <span className="text-[#475569]">
                    Bloqueada: {formatearFechaHora(rubrica.fechaBloqueo)}
                  </span>
                ) : rubrica.fechaPublicacion ? (
                  <span className="text-[#475569]">
                    Publicada: {formatearFechaHora(rubrica.fechaPublicacion)}
                  </span>
                ) : (
                  <span className="text-[#64748B]">Pendiente de publicación</span>
                )
              }
            />

            <KpiCard
              label="Criterios de Evaluación"
              value={String(rubrica.criterios.length)}
              unit={rubrica.criterios.length === 1 ? "criterio" : "criterios"}
              accentColor="blue"
              footer={
                <span className="text-[#64748B]">
                  {puedeGestionarRubricas && esEditable
                    ? "Edición habilitada"
                    : "Modo solo lectura"}
                </span>
              }
            />

            <KpiCard
              label="Suma de Pesos"
              value={`${sumaPesos.toFixed(2)}%`}
              unit="/ 100.00%"
              accentColor={sumaCompleta ? "emerald" : sumaExcedida ? "orange" : "amber"}
              footer={
                <span
                  className={
                    sumaCompleta
                      ? "font-medium text-[#10B981]"
                      : sumaExcedida
                        ? "font-medium text-[#EF4444]"
                        : "font-medium text-[#D97706]"
                  }
                >
                  {sumaCompleta
                    ? "Ponderación exacta alcanzada"
                    : sumaExcedida
                      ? `Excede por ${Math.abs(diferenciaPara100).toFixed(2)}%`
                      : `Falta asignar ${diferenciaPara100.toFixed(2)}%`}
                </span>
              }
            />

            <KpiCard
              label="Diferencia para 100%"
              value={`${diferenciaPara100 > 0 ? "+" : ""}${diferenciaPara100.toFixed(2)}%`}
              accentColor={sumaCompleta ? "emerald" : "slate"}
              footer={
                <span className="text-[#64748B]">
                  {sumaCompleta
                    ? "Lista para publicar"
                    : "Ajusta los pesos para llegar a 0.00%"}
                </span>
              }
            />
          </div>

          {/* Indicador en tiempo real de suma de pesos */}
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <h3 className="font-display text-sm font-bold text-[#0F172A]">
                  Distribución de Pesos Porcentuales
                </h3>
                <p className="text-xs text-[#64748B]">
                  Para publicar la Rúbrica de Evaluación, la suma de los pesos debe ser exactamente{" "}
                  <strong className="text-[#0F172A]">100.00%</strong>.
                </p>
              </div>
              <Badge variant={sumaCompleta ? "success" : sumaExcedida ? "danger" : "warning"}>
                {sumaPesos.toFixed(2)}% / 100.00%
              </Badge>
            </div>

            <div className="mt-3 h-3 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
              <div
                className={`h-full rounded-full transition-all duration-300 ${
                  sumaCompleta
                    ? "bg-[#10B981]"
                    : sumaExcedida
                      ? "bg-[#EF4444]"
                      : "bg-[#F59E0B]"
                }`}
                style={{ width: `${porcentajeBarra}%` }}
              />
            </div>

            <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-xs">
              <span className="text-[#475569]">
                {sumaCompleta
                  ? "Validación de suma de pesos cumplida."
                  : sumaExcedida
                    ? `Reduce los pesos en ${Math.abs(diferenciaPara100).toFixed(2)}% antes de publicar.`
                    : `Asigna ${diferenciaPara100.toFixed(2)}% adicional en criterios para habilitar la publicación válida.`}
              </span>
              <span className="font-mono text-[11px] text-[#64748B]">
                Objetivo: 100.00%
              </span>
            </div>
          </section>

          {/* Tabla de Criterios */}
          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] px-5 py-4">
              <div>
                <h3 className="font-display text-base font-bold text-[#0F172A]">
                  Criterios de Evaluación ({criteriosOrdenados.length})
                </h3>
                <p className="text-xs text-[#64748B]">
                  Ordenados secuencialmente según la definición registrada en la rúbrica.
                </p>
              </div>

              {puedeGestionarRubricas && esEditable && (
                <button
                  type="button"
                  onClick={() => {
                    setCriterioEnEdicion(null);
                    setModalCriterioAbierto(true);
                  }}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3 py-1.5 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                >
                  <Plus className="h-3.5 w-3.5" />
                  Agregar Criterio
                </button>
              )}
            </div>

            {criteriosOrdenados.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<ClipboardCheck className="h-5 w-5 text-[#94A3B8]" />}
                  title="Esta rúbrica aún no tiene criterios"
                  description="Agrega al menos un Criterio de Evaluación hasta completar exactamente 100.00% de peso porcentual."
                />
              </div>
            ) : (
              <div className="overflow-x-auto">
                <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-sm">
                  <thead className="bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <tr>
                      <th className="px-5 py-3">Orden</th>
                      <th className="px-5 py-3">Criterio y Descripción</th>
                      <th className="px-5 py-3 text-right">Peso (%)</th>
                      <th className="px-5 py-3 text-right">Escala de Puntaje</th>
                      {puedeGestionarRubricas && esEditable && (
                        <th className="px-5 py-3 text-right">Acciones</th>
                      )}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#F1F5F9]">
                    {criteriosOrdenados.map((criterio) => (
                      <tr key={criterio.id} className="hover:bg-[#F8FAFC]/70">
                        <td className="px-5 py-3.5 align-top">
                          <span className="inline-flex h-6 w-6 items-center justify-center rounded-md bg-[#F1F5F9] font-mono text-xs font-semibold text-[#475569]">
                            {criterio.orden}
                          </span>
                        </td>
                        <td className="px-5 py-3.5 align-top">
                          <p className="font-semibold text-[#0F172A]">{criterio.nombre}</p>
                          <p className="mt-0.5 max-w-2xl text-xs leading-relaxed text-[#475569]">
                            {criterio.descripcion}
                          </p>
                        </td>
                        <td className="px-5 py-3.5 text-right align-top">
                          <span className="inline-flex rounded-full border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-0.5 font-semibold text-[#EA580C] tabular-nums">
                            {criterio.pesoPorcentual.toFixed(2)}%
                          </span>
                        </td>
                        <td className="px-5 py-3.5 text-right align-top font-mono text-xs text-[#334155] tabular-nums">
                          {criterio.puntajeMinimo.toFixed(2)} — {criterio.puntajeMaximo.toFixed(2)}
                        </td>
                        {puedeGestionarRubricas && esEditable && (
                          <td className="px-5 py-3.5 text-right align-top">
                            <div className="inline-flex items-center justify-end gap-1.5">
                              <button
                                type="button"
                                onClick={() => {
                                  setCriterioEnEdicion(criterio);
                                  setModalCriterioAbierto(true);
                                }}
                                className="inline-flex items-center gap-1 rounded-md border border-[#E2E8F0] bg-white px-2.5 py-1 text-xs font-medium text-[#334155] hover:bg-[#F8FAFC]"
                              >
                                <Edit3 className="h-3.5 w-3.5" />
                                Editar
                              </button>
                              <button
                                type="button"
                                onClick={() => {
                                  setErrorEliminar(null);
                                  setCriterioEliminar(criterio);
                                }}
                                className="inline-flex items-center gap-1 rounded-md border border-[#FECACA] bg-white px-2.5 py-1 text-xs font-medium text-[#B91C1C] hover:bg-[#FEF2F2]"
                              >
                                <Trash2 className="h-3.5 w-3.5" />
                                Eliminar
                              </button>
                            </div>
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </div>
      )}
        </div>
      </PermissionGate>

      {/* Modales */}
      <CrearRubricaModal
        open={modalCrearAbierto}
        onClose={() => setModalCrearAbierto(false)}
        programas={programas}
        convocatorias={convocatorias}
        onCreated={(creada) =>
          actualizarRubricaActiva(
            creada,
            `Rúbrica "${creada.nombre}" creada en estado BORRADOR.`,
          )
        }
      />

      {rubrica && (
        <>
          <CriterioModal
            open={modalCriterioAbierto}
            onClose={() => {
              setModalCriterioAbierto(false);
              setCriterioEnEdicion(null);
            }}
            rubricaId={rubrica.id}
            sumaPesosActual={rubrica.sumaPesos}
            criterioEditar={criterioEnEdicion}
            onSaved={(actualizada) =>
              actualizarRubricaActiva(
                actualizada,
                criterioEnEdicion
                  ? "Criterio de Evaluación actualizado correctamente."
                  : "Criterio de Evaluación agregado correctamente.",
              )
            }
            onReloadRubrica={() => void cargarRubrica(rubrica.id)}
          />

          <PublicarRubricaModal
            open={modalPublicarAbierto}
            onClose={() => setModalPublicarAbierto(false)}
            rubrica={rubrica}
            onPublished={(publicada) =>
              actualizarRubricaActiva(
                publicada,
                `Rúbrica "${publicada.nombre}" publicada correctamente.`,
              )
            }
          />

          <ClonarRubricaModal
            open={modalClonarAbierto}
            onClose={() => setModalClonarAbierto(false)}
            rubricaOrigen={rubrica}
            programas={programas}
            convocatorias={convocatorias}
            onCloned={(clonada) =>
              actualizarRubricaActiva(
                clonada,
                `Rúbrica clonada correctamente como "${clonada.nombre}" en estado BORRADOR.`,
              )
            }
          />
        </>
      )}

      {/* Modal confirmación eliminación de criterio */}
      <Modal
        open={criterioEliminar !== null}
        onClose={() => setCriterioEliminar(null)}
        eyebrow="Confirmar eliminación · RF-07"
        title="Eliminar Criterio de Evaluación"
        subtitle="Esta acción retirará el criterio y recalculará la suma de pesos de la rúbrica."
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setCriterioEliminar(null)}
              disabled={eliminandoCriterio}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={confirmarEliminarCriterio}
              disabled={eliminandoCriterio}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#EF4444] px-4 py-2 text-sm font-semibold text-white hover:bg-[#DC2626] disabled:opacity-60"
            >
              <Trash2 className="h-4 w-4" />
              {eliminandoCriterio ? "Eliminando..." : "Eliminar Criterio"}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert error={errorEliminar} onDismiss={() => setErrorEliminar(null)} />
          {criterioEliminar && (
            <p className="text-sm text-[#334155]">
              ¿Deseas eliminar el criterio{" "}
              <strong className="text-[#0F172A]">{criterioEliminar.nombre}</strong> (peso{" "}
              <strong className="tabular-nums">{criterioEliminar.pesoPorcentual.toFixed(2)}%</strong>
              )?
            </p>
          )}
        </div>
      </Modal>
    </div>
  );
}
