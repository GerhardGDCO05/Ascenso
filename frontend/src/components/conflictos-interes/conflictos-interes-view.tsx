"use client";

import { referenciaVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import {
  CheckCircle2,
  Eye,
  Filter,
  RefreshCw,
  ShieldAlert,
  UserCheck,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { AsignarDelegacionModal } from "@/components/conflictos-interes/asignar-delegacion-modal";
import {
  ESTADOS_SEGUIMIENTO_CONFLICTO,
  badgeEstadoSeguimientoConflicto,
  etiquetaRolConflicto,
  etiquetaTipoDelegado,
  humanizarErrorConflictoInteres,
} from "@/components/conflictos-interes/conflictos-utils";
import { DeclararConflictoModal } from "@/components/conflictos-interes/declarar-conflicto-modal";
import { DetalleConflictoDrawer } from "@/components/conflictos-interes/detalle-conflicto-drawer";
import {
  etiquetaEstadoCatalogo,
  etiquetaEstadoSeguimientoConflicto,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { EvaluacionSubnav } from "@/components/evaluacion/evaluacion-subnav";
import {
  registrarNombreEnDirectorioMemoria,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import {
  leerHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { cargarConvocatoriasAuxiliares } from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import { listarConflictosInteres } from "@/lib/api/ms-pos/conflictos-interes.service";
import type {
  ConflictoInteresDto,
  ConvocatoriaAuxiliarOption,
  EstadoSeguimientoConflictoInteres,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora } from "@/lib/api/ms-prg/formatters";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

const PERMISO_GESTIONAR_CONFLICTOS = "conflictos_interes:gestionar";
const PERMISO_GESTIONAR_COMITES = "comites:gestionar";
const PERMISOS_ACCESO_RUBRICAS = ["rubricas:gestionar", "evaluaciones:calificar"] as const;
const PERMISOS_ACCESO_COMITES = ["comites:gestionar", "asignaciones:autorizar_excepcion"] as const;
const PERMISOS_ACCESO_EVALUACIONES = ["evaluaciones:calificar", "comites:gestionar"] as const;
const TAMANO_PAGINA = 10;

type ContadoresGlobales = Record<EstadoSeguimientoConflictoInteres, number | null>;

const CONTADORES_INICIALES: ContadoresGlobales = {
  REEMPLAZO_PENDIENTE: null,
  DELEGACION_PENDIENTE: null,
  REEMPLAZADO: null,
  DELEGADO: null,
};

export interface ConflictosInteresViewProps {
  initialConvocatoriaId?: string;
  initialEstadoSeguimiento?: string;
}

function normalizarEstadoInicial(valor?: string): string {
  if (!valor) return "";
  const limpio = valor.trim().toUpperCase();
  return (ESTADOS_SEGUIMIENTO_CONFLICTO as readonly string[]).includes(limpio) ? limpio : "";
}

export function ConflictosInteresView({
  initialConvocatoriaId,
  initialEstadoSeguimiento,
}: ConflictosInteresViewProps) {
  const { data: session, status } = useSession();
  const permissions = session?.user?.permissions ?? [];
  const usuarioActualId = session?.user?.id ?? null;
  const usuarioActualNombre = session?.user?.name ?? null;

  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const puedeGestionarConflictos = tienePermiso(permissions, PERMISO_GESTIONAR_CONFLICTOS);
  const puedeDeclararCoordinador = tienePermiso(permissions, PERMISO_GESTIONAR_COMITES);
  const puedeAccederRubricas = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_RUBRICAS);
  const puedeAccederComites = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_COMITES);
  const puedeAccederEvaluaciones = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_EVALUACIONES);

  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAuxiliarOption[]>([]);
  const [catalogoConvocatoriasCargado, setCatalogoConvocatoriasCargado] = useState(false);
  const [sugerenciasHistorial, setSugerenciasHistorial] = useState<HistorialSupervisionItem[]>([]);

  const [filtroConvocatoriaId, setFiltroConvocatoriaId] = useState(() =>
    initialConvocatoriaId && esGuidValido(initialConvocatoriaId)
      ? initialConvocatoriaId.trim()
      : "",
  );
  const [filtroEstado, setFiltroEstado] = useState(() =>
    normalizarEstadoInicial(initialEstadoSeguimiento),
  );
  const [pagina, setPagina] = useState(1);

  const [conflictos, setConflictos] = useState<ConflictoInteresDto[]>([]);
  const [totalConflictos, setTotalConflictos] = useState(0);
  const [cargandoBandeja, setCargandoBandeja] = useState(false);
  const [errorBandeja, setErrorBandeja] = useState<unknown>(null);

  const [contadores, setContadores] = useState<ContadoresGlobales>(CONTADORES_INICIALES);
  const [cargandoContadores, setCargandoContadores] = useState(false);

  const [modalDeclararAbierto, setModalDeclararAbierto] = useState(false);
  const [conflictoDetalle, setConflictoDetalle] = useState<ConflictoInteresDto | null>(null);
  const [conflictoDelegar, setConflictoDelegar] = useState<ConflictoInteresDto | null>(null);
  const [avisoGlobal, setAvisoGlobal] = useState<string | null>(null);

  const solicitudBandejaRef = useRef(0);

  useEffect(() => {
    registrarNombreEnDirectorioMemoria(usuarioActualId, usuarioActualNombre);
  }, [usuarioActualId, usuarioActualNombre]);

  const convocatoriasPorId = useMemo(
    () => new Map(convocatorias.map((item) => [item.id, item])),
    [convocatorias],
  );

  const opcionesConvocatoriasFiltro = useMemo<OpcionCombobox<ConvocatoriaAuxiliarOption>[]>(
    () =>
      convocatorias.map((conv) => ({
        valor: conv.id,
        etiqueta: `${conv.codigo} — ${conv.nombre}`,
        detalle: etiquetaEstadoCatalogo(conv.estado),
        textoBusqueda: `${conv.codigo} ${conv.nombre}`,
        meta: conv,
      })),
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

  useEffect(() => {
    if (!puedeGestionarConflictos) return;
    let cancelado = false;
    cargarConvocatoriasAuxiliares()
      .then((lista) => {
        if (!cancelado) {
          setConvocatorias(lista);
          setCatalogoConvocatoriasCargado(true);
        }
      })
      .catch(() => {
        if (!cancelado) {
          setCatalogoConvocatoriasCargado(true);
        }
      });
    return () => {
      cancelado = true;
    };
  }, [puedeGestionarConflictos]);

  const cargarContadoresGlobales = useCallback(async () => {
    if (!puedeGestionarConflictos) return;
    setCargandoContadores(true);

    const resultados = await Promise.allSettled(
      ESTADOS_SEGUIMIENTO_CONFLICTO.map((estado) =>
        listarConflictosInteres({
          estadoSeguimiento: estado,
          pagina: 1,
          tamano: 1,
        }),
      ),
    );

    const siguientes: ContadoresGlobales = { ...CONTADORES_INICIALES };
    ESTADOS_SEGUIMIENTO_CONFLICTO.forEach((estado, indice) => {
      const resultado = resultados[indice];
      siguientes[estado] =
        resultado && resultado.status === "fulfilled" ? resultado.value.total : null;
    });

    setContadores(siguientes);
    setCargandoContadores(false);
  }, [puedeGestionarConflictos]);

  const cargarBandeja = useCallback(async () => {
    if (!puedeGestionarConflictos) return;
    const solicitudId = ++solicitudBandejaRef.current;
    setCargandoBandeja(true);
    setErrorBandeja(null);

    try {
      const respuesta = await listarConflictosInteres({
        convocatoriaId: filtroConvocatoriaId || undefined,
        estadoSeguimiento: filtroEstado || undefined,
        pagina,
        tamano: TAMANO_PAGINA,
      });
      if (solicitudBandejaRef.current !== solicitudId) {
        return;
      }
      setConflictos(respuesta.items);
      setTotalConflictos(respuesta.total);
    } catch (err) {
      if (solicitudBandejaRef.current !== solicitudId) {
        return;
      }
      setErrorBandeja(err);
    } finally {
      if (solicitudBandejaRef.current === solicitudId) {
        setCargandoBandeja(false);
      }
    }
  }, [puedeGestionarConflictos, filtroConvocatoriaId, filtroEstado, pagina]);

  useEffect(() => {
    return () => {
      solicitudBandejaRef.current += 1;
    };
  }, []);

  useEffect(() => {
    if (puedeGestionarConflictos) {
      void cargarContadoresGlobales();
    }
  }, [puedeGestionarConflictos, cargarContadoresGlobales]);

  useEffect(() => {
    if (puedeGestionarConflictos) {
      void cargarBandeja();
    }
  }, [puedeGestionarConflictos, cargarBandeja]);

  const refrescarTodo = useCallback(() => {
    if (!puedeGestionarConflictos) return;
    void cargarContadoresGlobales();
    void cargarBandeja();
  }, [puedeGestionarConflictos, cargarContadoresGlobales, cargarBandeja]);

  function abrirModalDeclaracionCoordinador() {
    setSugerenciasHistorial(leerHistorialSupervision());
    setModalDeclararAbierto(true);
  }

  function manejarConflictoCoordinadorDeclarado(registrado: ConflictoInteresDto) {
    setAvisoGlobal(
      `Conflicto de Interés registrado de manera irreversible para la postulación (${referenciaVisible(registrado.postulacionId, "Postulación")}). Quedó pendiente de asignación de Autoridad Delegada.`,
    );
    refrescarTodo();
  }

  function manejarDelegadoAsignado(actualizado: ConflictoInteresDto) {
    setAvisoGlobal(
      `Autoridad Delegada asignada correctamente para la postulación (${referenciaVisible(actualizado.postulacionId, "Postulación")}).`,
    );
    setConflictoDetalle((prev) => (prev && prev.id === actualizado.id ? actualizado : prev));
    refrescarTodo();
  }

  function formatearValorKpi(valor: number | null): string {
    if (cargandoContadores && valor === null) {
      return "…";
    }
    return valor === null ? "—" : String(valor);
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h1 className="mt-1 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Conflictos de Interés
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Registra declaraciones irreversibles de conflicto de interés, da seguimiento a
            reemplazos de evaluadores y asigna Autoridades Delegadas sobre postulaciones.
          </p>
        </div>

        {puedeGestionarConflictos && (
          <button
            type="button"
            onClick={refrescarTodo}
            disabled={cargandoBandeja || cargandoContadores}
            className="inline-flex items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 text-[#F97316] ${
                cargandoBandeja || cargandoContadores ? "animate-spin" : ""
              }`}
            />
            Actualizar alertas
          </button>
        )}
      </div>

      <EvaluacionSubnav />

      {status !== "loading" && !puedeGestionarConflictos && !puedeDeclararCoordinador && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-sm text-[#92400E]"
        >
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
          <div className="space-y-2">
            <p className="font-semibold">Acceso restringido a Conflictos de Interés</p>
            <p className="text-xs leading-relaxed">
              Tu cuenta no cuenta actualmente con permisos habilitados para consultar la bandeja de
              conflictos de interés ni para registrar declaraciones desde esta pantalla.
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
              {puedeAccederEvaluaciones && (
                <Link
                  href="/evaluaciones"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Evaluaciones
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

      <PermissionGate permission={PERMISO_GESTIONAR_COMITES}>
        <section className="flex flex-col gap-4 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-5 sm:flex-row sm:items-center sm:justify-between">
          <div className="space-y-1">
            <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
              <ShieldAlert className="h-3.5 w-3.5" />
              {EYEBROW_EVALUACION_COMITE}
            </span>
            <h2 className="font-display text-lg font-bold text-[#0F172A]">
              ¿Presentas un Conflicto de Interés sobre una postulación?
            </h2>
            <p className="max-w-2xl text-xs leading-relaxed text-[#7C2D12]">
              Si existe un vínculo personal, académico o profesional con una postulación bajo tu
              gestión, registra una declaración irreversible para apartarte y habilitar la
              designación de una Autoridad Delegada.
            </p>
          </div>
          <button
            type="button"
            onClick={abrirModalDeclaracionCoordinador}
            className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
          >
            <ShieldAlert className="h-4 w-4" />
            Declarar conflicto de interés
          </button>
        </section>
      </PermissionGate>

      <PermissionGate permission={PERMISO_GESTIONAR_CONFLICTOS}>
        <div className="space-y-6">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard
              label="Reemplazo pendiente"
              value={formatearValorKpi(contadores.REEMPLAZO_PENDIENTE)}
              unit="alertas"
              accentColor="amber"
              footer={<span className="text-[#64748B]">Evaluadores sin sustituto asignado</span>}
            />
            <KpiCard
              label="Delegación pendiente"
              value={formatearValorKpi(contadores.DELEGACION_PENDIENTE)}
              unit="alertas"
              accentColor="orange"
              footer={<span className="text-[#64748B]">Requieren Autoridad Delegada</span>}
            />
            <KpiCard
              label="Reemplazados"
              value={formatearValorKpi(contadores.REEMPLAZADO)}
              unit="casos"
              accentColor="emerald"
              footer={<span className="text-[#64748B]">Evaluación reasignada en comité</span>}
            />
            <KpiCard
              label="Delegados"
              value={formatearValorKpi(contadores.DELEGADO)}
              unit="casos"
              accentColor="blue"
              footer={<span className="text-[#64748B]">Autoridad Delegada designada</span>}
            />
          </div>

          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 lg:flex-row lg:items-center lg:justify-between">
              <div>
                <h2 className="font-display text-base font-bold text-[#0F172A]">
                  Bandeja de Alertas y Delegación
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Seguimiento operativo de conflictos declarados sin datos personales del
                  postulante.
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <Filter className="h-3.5 w-3.5 text-[#64748B]" />
                {convocatorias.length > 0 ? (
                  <ComboboxBuscable
                    opciones={opcionesConvocatoriasFiltro}
                    valor={filtroConvocatoriaId}
                    onSeleccionar={(nuevoId) => {
                      setFiltroConvocatoriaId(nuevoId);
                      setPagina(1);
                    }}
                    placeholder="Filtrar por Convocatoria..."
                    ariaLabel="Filtrar conflictos por Convocatoria"
                    textoSinResultados="Sin convocatorias coincidentes"
                    tamano="sm"
                    className="w-64"
                  />
                ) : catalogoConvocatoriasCargado ? (
                  <span className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1.5 text-[11px] text-[#64748B]">
                    Catálogo de convocatorias no disponible
                  </span>
                ) : null}

                <select
                  aria-label="Filtrar conflictos por estado de seguimiento"
                  value={filtroEstado}
                  onChange={(e) => {
                    setFiltroEstado(e.target.value);
                    setPagina(1);
                  }}
                  className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
                >
                  <option value="">Todos los estados</option>
                  {ESTADOS_SEGUIMIENTO_CONFLICTO.map((estado) => (
                    <option key={estado} value={estado}>
                      {etiquetaEstadoSeguimientoConflicto(estado)}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {errorBandeja !== null && (
              <div className="p-4">
                <ProblemAlert
                  error={humanizarErrorConflictoInteres(errorBandeja)}
                  onDismiss={() => setErrorBandeja(null)}
                  ocultarMetadatosTecnicos
                />
              </div>
            )}

            {cargandoBandeja ? (
              <div className="space-y-3 p-5">
                <Skeleton className="h-12 w-full rounded-lg" />
                <Skeleton className="h-12 w-full rounded-lg" />
                <Skeleton className="h-12 w-full rounded-lg" />
              </div>
            ) : conflictos.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<ShieldAlert className="h-5 w-5 text-[#94A3B8]" />}
                  title="No se encontraron conflictos de interés"
                  description={
                    filtroConvocatoriaId || filtroEstado
                      ? "No existen registros que coincidan con los filtros seleccionados."
                      : "Aún no se han declarado conflictos de interés en las convocatorias activas."
                  }
                />
              </div>
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                    <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      <tr>
                        <th className="px-5 py-3">Postulación</th>
                        <th className="px-5 py-3">Convocatoria</th>
                        <th className="px-5 py-3">Declarante</th>
                        <th className="px-5 py-3">Estado</th>
                        <th className="px-5 py-3">Seguimiento</th>
                        <th className="px-5 py-3 text-right">Acciones</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#F1F5F9]">
                      {conflictos.map((item) => {
                        const badge = badgeEstadoSeguimientoConflicto(item.estadoSeguimiento);
                        const requiereDelegacion =
                          item.estadoSeguimiento === "DELEGACION_PENDIENTE";
                        const nombreDeclarante = obtenerNombrePorSubjectId(
                          item.usuarioDeclaranteId,
                        );
                        const nombreDelegado = item.usuarioReemplazoDelegadoId
                          ? obtenerNombrePorSubjectId(item.usuarioReemplazoDelegadoId)
                          : null;

                        return (
                          <tr key={item.id} className="hover:bg-[#F8FAFC]/80">
                            <td className="px-5 py-3.5">
                              <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#0F172A]">
                                {referenciaVisible(item.postulacionId, "Postulación")}
                              </code>
                              <p className="mt-0.5 text-[11px] text-[#94A3B8]">
                                {formatearFechaHora(item.fechaDeclaracion)}
                              </p>
                            </td>
                            <td className="px-5 py-3.5 text-[#334155]">
                              {obtenerEtiquetaConvocatoria(item.convocatoriaId)}
                            </td>
                            <td className="px-5 py-3.5">
                              <p className="font-semibold text-[#0F172A]">
                                {etiquetaRolConflicto(item.rolDeclarante)}
                              </p>
                              {nombreDeclarante ? (
                                <p className="text-[11px] font-medium text-[#334155]">
                                  {nombreDeclarante}
                                </p>
                              ) : (
                                <code className="font-mono text-[11px] text-[#64748B]">
                                  {referenciaVisible(item.usuarioDeclaranteId, "Persona")}
                                </code>
                              )}
                            </td>
                            <td className="px-5 py-3.5">
                              <Badge variant={badge.variant} dot>
                                {badge.label}
                              </Badge>
                            </td>
                            <td className="px-5 py-3.5 text-[#475569]">
                              {item.estadoSeguimiento === "DELEGADO" ? (
                                <div>
                                  <p className="font-medium text-[#0F172A]">
                                    {etiquetaTipoDelegado(item.tipoDelegado)}
                                  </p>
                                  {item.usuarioReemplazoDelegadoId &&
                                    (nombreDelegado ? (
                                      <p className="text-[11px] text-[#334155]">{nombreDelegado}</p>
                                    ) : (
                                      <p className="font-mono text-[11px] text-[#64748B]">
                                        {referenciaVisible(item.usuarioReemplazoDelegadoId, "Persona")}
                                      </p>
                                    ))}
                                </div>
                              ) : item.estadoSeguimiento === "REEMPLAZADO" ? (
                                <span className="text-[#0F172A]">Evaluador de reemplazo activo</span>
                              ) : item.estadoSeguimiento === "DELEGACION_PENDIENTE" ? (
                                <span className="text-[#9A3412]">
                                  Pendiente de Autoridad Delegada
                                </span>
                              ) : (
                                <span className="text-[#92400E]">
                                  Pendiente de reemplazo en comité
                                </span>
                              )}
                            </td>
                            <td className="px-5 py-3.5 text-right">
                              <div className="inline-flex flex-wrap items-center justify-end gap-2">
                                <button
                                  type="button"
                                  onClick={() => setConflictoDetalle(item)}
                                  className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#334155] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                                >
                                  <Eye className="h-3.5 w-3.5" />
                                  Ver detalle
                                </button>
                                {requiereDelegacion && (
                                  <button
                                    type="button"
                                    onClick={() => setConflictoDelegar(item)}
                                    className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3 py-1.5 text-xs font-semibold text-white shadow-2xs transition-colors hover:bg-[#EA580C]"
                                  >
                                    <UserCheck className="h-3.5 w-3.5" />
                                    Asignar delegación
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
                  pagina={pagina}
                  tamanoPagina={TAMANO_PAGINA}
                  totalRegistros={totalConflictos}
                  onChangePagina={setPagina}
                  etiquetaEntidad="conflictos"
                />
              </>
            )}
          </section>
        </div>
      </PermissionGate>

      <DeclararConflictoModal
        open={modalDeclararAbierto}
        onClose={() => setModalDeclararAbierto(false)}
        rolDeclarante="COORDINADOR"
        postulacionBloqueada={false}
        sugerenciasPostulacion={sugerenciasHistorial}
        onDeclarado={manejarConflictoCoordinadorDeclarado}
      />

      <DetalleConflictoDrawer
        open={conflictoDetalle !== null}
        onClose={() => setConflictoDetalle(null)}
        conflicto={conflictoDetalle}
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(conflictoDetalle?.convocatoriaId)}
        puedeAsignarDelegacion={puedeGestionarConflictos}
        onSolicitarDelegacion={(item) => {
          setConflictoDetalle(null);
          setConflictoDelegar(item);
        }}
      />

      <AsignarDelegacionModal
        open={conflictoDelegar !== null}
        onClose={() => setConflictoDelegar(null)}
        conflicto={conflictoDelegar}
        usuarioActualId={usuarioActualId}
        etiquetaConvocatoria={obtenerEtiquetaConvocatoria(conflictoDelegar?.convocatoriaId)}
        onDelegadoAsignado={manejarDelegadoAsignado}
      />
    </div>
  );
}
