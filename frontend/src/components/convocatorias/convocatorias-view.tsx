"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useSession } from "next-auth/react";
import {
  CheckCircle2,
  Megaphone,
  Plus,
  RefreshCw,
  Search,
  ShieldAlert,
} from "lucide-react";
import { AdmisionSubnav } from "@/components/admision/admision-subnav";
import { PermissionGate } from "@/components/auth/permission-gate";
import { ConvocatoriaModal } from "@/components/convocatorias/convocatoria-modal";
import { DocumentosConvocatoriaDrawer } from "@/components/convocatorias/documentos-convocatoria-drawer";
import { formatearFechaCortaCaracas } from "@/components/convocatorias/fechas-caracas";
import { PublicarConvocatoriaModal } from "@/components/convocatorias/publicar-convocatoria-modal";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarConvocatorias } from "@/lib/api/ms-prg/convocatorias.service";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type {
  ConvocatoriaDetalleDto,
  ConvocatoriaResumenDto,
  EstadoConvocatoriaCodigo,
  PaginadoResponse,
  ProgramaBecaResumenDto,
  UniversidadResumenDto,
} from "@/lib/api/ms-prg/types";
import { consultarUniversidades } from "@/lib/api/ms-prg/universidades.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { tienePermiso, tieneRol } from "@/lib/auth/permissions";

const TAMANO_PAGINA = 12;

type FiltroEstadoConvocatoria = "" | EstadoConvocatoriaCodigo;

const OPCIONES_ESTADO: readonly { valor: FiltroEstadoConvocatoria; etiqueta: string }[] = [
  { valor: "", etiqueta: "Todas" },
  { valor: "BORRADOR", etiqueta: "Borrador" },
  { valor: "PUBLICADA", etiqueta: "Publicada" },
  { valor: "CERRADA", etiqueta: "Cerrada" },
  { valor: "CANCELADA", etiqueta: "Cancelada" },
];

function renderBadgeEstado(estado: string) {
  switch (estado.toUpperCase()) {
    case "BORRADOR":
      return <Badge variant="warning">Borrador</Badge>;
    case "PUBLICADA":
      return <Badge variant="success">Publicada</Badge>;
    case "CERRADA":
      return <Badge variant="neutral">Cerrada</Badge>;
    case "CANCELADA":
      return <Badge variant="danger">Cancelada</Badge>;
    default:
      return <Badge variant="neutral">{estado}</Badge>;
  }
}

function ConvocatoriasContenido() {
  const { data: session, status: estadoSesion } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const roles = session?.user?.roles ?? [];
  const sinAlcanceProgramas =
    estadoSesion !== "loading" &&
    !tieneRol(roles, "DIRECCION") &&
    !tieneRol(roles, "COORDINADOR_PROGRAMA");

  const puedeCrear = tienePermiso(permisos, "convocatorias:crear");
  const puedeEditar = tienePermiso(permisos, "convocatorias:editar");
  const puedePublicar = tienePermiso(permisos, "convocatorias:publicar");

  const [paginaData, setPaginaData] = useState<PaginadoResponse<ConvocatoriaResumenDto>>({
    items: [],
    pagina: 1,
    tamanoPagina: TAMANO_PAGINA,
    totalRegistros: 0,
  });

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [universidades, setUniversidades] = useState<UniversidadResumenDto[]>([]);
  const [cargandoCatalogos, setCargandoCatalogos] = useState(false);
  const [errorCatalogos, setErrorCatalogos] = useState<string | null>(null);

  const [busqueda, setBusqueda] = useState("");
  const [busquedaDebounced, setBusquedaDebounced] = useState("");
  const [filtroProgramaId, setFiltroProgramaId] = useState("");
  const [filtroEstado, setFiltroEstado] = useState<FiltroEstadoConvocatoria>("");
  const [paginaActual, setPaginaActual] = useState(1);

  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [modalConvocatoriaAbierto, setModalConvocatoriaAbierto] = useState(false);
  const [convocatoriaModalId, setConvocatoriaModalId] = useState<string | null>(null);
  const [modalSoloLectura, setModalSoloLectura] = useState(false);

  const [convocatoriaDrawerDocs, setConvocatoriaDrawerDocs] =
    useState<ConvocatoriaResumenDto | null>(null);
  const [convocatoriaPublicar, setConvocatoriaPublicar] =
    useState<ConvocatoriaResumenDto | null>(null);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setBusquedaDebounced(busqueda.trim());
      setPaginaActual(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [busqueda]);

  const cargarCatalogos = useCallback(async () => {
    setCargandoCatalogos(true);
    setErrorCatalogos(null);
    try {
      const [resProgramas, resPeriodos, resUniversidades] = await Promise.allSettled([
        consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
        listarPeriodosAcademicos(),
        consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
      ]);

      const fallidos: string[] = [];
      if (resProgramas.status === "fulfilled") {
        setProgramas(resProgramas.value.items);
      } else {
        fallidos.push("programas de beca");
      }
      if (resPeriodos.status === "fulfilled") {
        setPeriodos(resPeriodos.value);
      } else {
        fallidos.push("periodos académicos");
      }
      if (resUniversidades.status === "fulfilled") {
        setUniversidades(resUniversidades.value.items);
      } else {
        fallidos.push("universidades aliadas");
      }

      if (fallidos.length > 0) {
        setErrorCatalogos(
          `No se pudieron cargar los siguientes catálogos: ${fallidos.join(", ")}. Algunos nombres o selectores pueden mostrarse incompletos.`,
        );
      }
    } finally {
      setCargandoCatalogos(false);
    }
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  const cargarConvocatorias = useCallback(async () => {
    setCargando(true);
    setErrorCarga(null);
    try {
      const res = await consultarConvocatorias({
        pagina: paginaActual,
        tamanoPagina: TAMANO_PAGINA,
        estado: filtroEstado,
        programaBecaId: filtroProgramaId || undefined,
        busqueda: busquedaDebounced || undefined,
      });
      setPaginaData(res);
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, [paginaActual, filtroEstado, filtroProgramaId, busquedaDebounced]);

  useEffect(() => {
    void cargarConvocatorias();
  }, [cargarConvocatorias]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, ProgramaBecaResumenDto>();
    for (const p of programas) {
      mapa.set(p.id, p);
    }
    return mapa;
  }, [programas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, PeriodoAcademicoDto>();
    for (const p of periodos) {
      mapa.set(p.id, p);
    }
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const p of programas) {
      mapa.set(p.id, p.nombre);
    }
    for (const p of periodos) {
      mapa.set(p.id, `${p.codigo} · ${p.nombre}`);
    }
    for (const u of universidades) {
      mapa.set(u.id, u.nombre);
    }
    return mapa;
  }, [programas, periodos, universidades]);

  function obtenerNombrePrograma(programaBecaId: string): string {
    return mapaProgramas.get(programaBecaId)?.nombre ?? "Programa de Beca";
  }

  function obtenerEtiquetaPeriodo(periodoAcademicoId: string): string {
    const periodo = mapaPeriodos.get(periodoAcademicoId);
    return periodo ? `${periodo.codigo} · ${periodo.nombre}` : "Periodo académico";
  }

  function abrirCrear() {
    setConvocatoriaModalId(null);
    setModalSoloLectura(false);
    setModalConvocatoriaAbierto(true);
  }

  function abrirEditar(conv: ConvocatoriaResumenDto) {
    setConvocatoriaModalId(conv.id);
    setModalSoloLectura(false);
    setModalConvocatoriaAbierto(true);
  }

  function abrirDetalle(conv: ConvocatoriaResumenDto) {
    setConvocatoriaModalId(conv.id);
    setModalSoloLectura(true);
    setModalConvocatoriaAbierto(true);
  }

  function manejarGuardada(convocatoria: ConvocatoriaDetalleDto, fueCreacion: boolean) {
    setModalConvocatoriaAbierto(false);
    setConvocatoriaModalId(null);
    setMensajeExito(
      fueCreacion
        ? `Convocatoria ${convocatoria.codigo} guardada en estado Borrador.`
        : `Convocatoria ${convocatoria.codigo} actualizada correctamente.`,
    );
    void cargarConvocatorias();
  }

  function manejarPublicada(convocatoria: ConvocatoriaDetalleDto) {
    setConvocatoriaPublicar(null);
    setMensajeExito(
      `Convocatoria ${convocatoria.codigo} publicada oficialmente y abierta al ciclo de postulación.`,
    );
    void cargarConvocatorias();
  }

  const hayFiltrosActivos = Boolean(busqueda.trim() || filtroProgramaId || filtroEstado);

  return (
    <div className="space-y-6">
      <AdmisionSubnav />

      {/* Encabezado de página (sin tarjetas KPI) */}
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
            Convocatorias de Becas
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Configura ciclos de postulación, criterios de elegibilidad, documentos exigidos y
            publicación oficial.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <button
            type="button"
            onClick={() => void cargarConvocatorias()}
            disabled={cargando}
            className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-medium text-[#475569] shadow-2xs transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60"
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>

          {puedeCrear && (
            <button
              type="button"
              onClick={abrirCrear}
              className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
            >
              <Plus className="h-4 w-4" />
              Nueva convocatoria
            </button>
          )}
        </div>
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
        error={humanizarErrorServidor(errorCarga, mapaNombresErrores)}
        ocultarMetadatosTecnicos
        onDismiss={() => setErrorCarga(null)}
      />

      {errorCatalogos && (
        <div
          role="alert"
          className="flex flex-col gap-2 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E] sm:flex-row sm:items-center sm:justify-between"
        >
          <span>{errorCatalogos}</span>
          <button
            type="button"
            onClick={() => void cargarCatalogos()}
            className="shrink-0 font-semibold text-[#B45309] underline-offset-2 hover:underline"
          >
            Reintentar catálogos
          </button>
        </div>
      )}

      {/* Barra de filtros compacta */}
      <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="grid grid-cols-1 gap-4 md:grid-cols-12">
          <div className="md:col-span-6">
            <label
              htmlFor="conv-buscar"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Buscar convocatoria
            </label>
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#64748B]" />
              <input
                id="conv-buscar"
                type="search"
                value={busqueda}
                onChange={(e) => setBusqueda(e.target.value)}
                placeholder="Buscar por código o nombre de convocatoria..."
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-2 pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
          </div>

          <div className="md:col-span-6">
            <label
              htmlFor="conv-filtro-programa"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Programa de Beca
            </label>
            <select
              id="conv-filtro-programa"
              value={filtroProgramaId}
              onChange={(e) => {
                setFiltroProgramaId(e.target.value);
                setPaginaActual(1);
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
            >
              <option value="">Todos los programas</option>
              {programas.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.nombre}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 border-t border-[#F1F5F9] pt-3">
          <span className="mr-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
            Estado:
          </span>
          {OPCIONES_ESTADO.map((opcion) => {
            const activo = filtroEstado === opcion.valor;
            return (
              <button
                key={opcion.valor || "TODAS"}
                type="button"
                aria-pressed={activo}
                onClick={() => {
                  setFiltroEstado(opcion.valor);
                  setPaginaActual(1);
                }}
                className={`rounded-full border px-3 py-1 text-xs font-medium transition-colors ${
                  activo
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#C2410C]"
                    : "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
                }`}
              >
                {opcion.etiqueta}
              </button>
            );
          })}
        </div>
      </div>

      {/* Tabla paginada de convocatorias */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col gap-2 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2.5">
            <h2 className="font-display text-base font-semibold text-[#0F172A]">
              Listado de Convocatorias
            </h2>
            <span className="rounded-full bg-[#F1F5F9] px-2.5 py-0.5 text-xs font-medium text-[#475569] tabular-nums">
              {paginaData.totalRegistros}{" "}
              {paginaData.totalRegistros === 1 ? "convocatoria" : "convocatorias"}
            </span>
          </div>
          <span className="text-xs font-medium text-[#64748B]">Ciclos oficiales de admisión</span>
        </div>

        {cargando ? (
          <div className="space-y-3 p-5">
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
          </div>
        ) : paginaData.items.length === 0 && Boolean(errorCarga) ? null : paginaData.items.length === 0 ? (
          <div className="p-6">
            {!hayFiltrosActivos && sinAlcanceProgramas ? (
              <EmptyState
                icon={<ShieldAlert className="h-5 w-5 text-[#D97706]" />}
                title="Tu cuenta no tiene alcance de programas asignado"
                description="Para visualizar o gestionar convocatorias necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
              />
            ) : (
              <EmptyState
                icon={<Megaphone className="h-5 w-5" />}
                title={
                  hayFiltrosActivos
                    ? "No hay convocatorias que coincidan con los filtros"
                    : "Aún no hay convocatorias registradas"
                }
                description={
                  hayFiltrosActivos
                    ? "Ajusta los filtros de búsqueda, programa o estado para ver otros ciclos."
                    : "Crea la primera convocatoria en borrador para configurar fechas, criterios y documentos requeridos."
                }
                action={
                  hayFiltrosActivos ? (
                    <button
                      type="button"
                      onClick={() => {
                        setBusqueda("");
                        setFiltroProgramaId("");
                        setFiltroEstado("");
                        setPaginaActual(1);
                      }}
                      className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
                    >
                      Limpiar filtros
                    </button>
                  ) : puedeCrear ? (
                    <button
                      type="button"
                      onClick={abrirCrear}
                      className="rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white hover:bg-[#EA580C]"
                    >
                      + Nueva convocatoria
                    </button>
                  ) : undefined
                }
              />
            )}
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full border-collapse text-left">
                <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC]">
                  <tr>
                    <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Convocatoria
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Programa de Beca
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Periodo Académico
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Ventana de Postulación
                    </th>
                    <th className="px-4 py-3 text-right text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Cupos
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Estado
                    </th>
                    <th className="px-5 py-3 text-right text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Acciones
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {paginaData.items.map((conv) => {
                    const esBorrador = conv.estado === "BORRADOR";
                    return (
                      <tr
                        key={conv.id}
                        className="bg-white transition-colors hover:bg-[#F8FAFC]"
                      >
                        <td className="px-5 py-3.5">
                          <div className="flex flex-col gap-0.5">
                            <span className="text-sm font-medium text-[#0F172A]">
                              {conv.nombre}
                            </span>
                            <span className="whitespace-nowrap text-xs font-medium text-[#64748B] tabular-nums">
                              {conv.codigo}
                            </span>
                          </div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-sm text-[#0F172A]">
                          {obtenerNombrePrograma(conv.programaBecaId)}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-sm text-[#475569] tabular-nums">
                          {obtenerEtiquetaPeriodo(conv.periodoAcademicoId)}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-sm text-[#0F172A] tabular-nums">
                          {formatearFechaCortaCaracas(conv.fechaApertura)} —{" "}
                          {formatearFechaCortaCaracas(conv.fechaCierre)}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right text-sm font-medium text-[#0F172A] tabular-nums">
                          {conv.cuposAsignados}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          {renderBadgeEstado(conv.estado)}
                        </td>
                        <td className="px-5 py-3.5 text-right">
                          <div className="inline-flex items-center justify-end gap-1.5">
                            {esBorrador ? (
                              <>
                                <button
                                  type="button"
                                  onClick={() => setConvocatoriaDrawerDocs(conv)}
                                  className="whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9]"
                                >
                                  Documentos
                                </button>
                                {puedeEditar ? (
                                  <button
                                    type="button"
                                    onClick={() => abrirEditar(conv)}
                                    className="whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9]"
                                  >
                                    Editar
                                  </button>
                                ) : (
                                  <button
                                    type="button"
                                    onClick={() => abrirDetalle(conv)}
                                    className="whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9]"
                                  >
                                    Ver detalle
                                  </button>
                                )}
                                {puedePublicar && (
                                  <button
                                    type="button"
                                    onClick={() => setConvocatoriaPublicar(conv)}
                                    className="whitespace-nowrap rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1.5 text-xs font-semibold text-[#C2410C] transition-colors hover:bg-[#FFEDD5]"
                                  >
                                    Publicar
                                  </button>
                                )}
                              </>
                            ) : (
                              <>
                                <button
                                  type="button"
                                  onClick={() => abrirDetalle(conv)}
                                  className="whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9]"
                                >
                                  Ver detalle
                                </button>
                                <button
                                  type="button"
                                  onClick={() => setConvocatoriaDrawerDocs(conv)}
                                  className="whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F1F5F9]"
                                >
                                  Documentos
                                </button>
                              </>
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
              pagina={paginaData.pagina}
              tamanoPagina={paginaData.tamanoPagina}
              totalRegistros={paginaData.totalRegistros}
              onChangePagina={(nueva) => setPaginaActual(nueva)}
              etiquetaEntidad="convocatorias"
            />
          </>
        )}
      </div>

      {/* Modal Crear / Editar / Ver Detalle */}
      <ConvocatoriaModal
        open={modalConvocatoriaAbierto}
        convocatoriaId={convocatoriaModalId}
        soloLectura={modalSoloLectura}
        usuarioId={session?.user?.id ?? session?.user?.email ?? undefined}
        codigosExistentes={paginaData.items.map((item) => item.codigo)}
        programasDisponibles={programas}
        periodosDisponibles={periodos}
        universidadesDisponibles={universidades}
        cargandoCatalogos={cargandoCatalogos}
        onReintentarCatalogos={() => void cargarCatalogos()}
        onClose={() => {
          setModalConvocatoriaAbierto(false);
          setConvocatoriaModalId(null);
        }}
        onGuardada={manejarGuardada}
      />

      {/* Drawer Documentos Requeridos (RF-03.1) */}
      <DocumentosConvocatoriaDrawer
        convocatoria={convocatoriaDrawerDocs}
        puedeEditar={puedeEditar}
        onClose={() => setConvocatoriaDrawerDocs(null)}
        onCambioDocumentos={() => void cargarConvocatorias()}
      />

      {/* Modal Confirmar Publicación */}
      <PublicarConvocatoriaModal
        convocatoriaId={convocatoriaPublicar?.id ?? null}
        nombrePrograma={
          convocatoriaPublicar ? obtenerNombrePrograma(convocatoriaPublicar.programaBecaId) : ""
        }
        nombrePeriodo={
          convocatoriaPublicar ? obtenerEtiquetaPeriodo(convocatoriaPublicar.periodoAcademicoId) : ""
        }
        onClose={() => setConvocatoriaPublicar(null)}
        onAbrirDocumentos={() => {
          if (convocatoriaPublicar) {
            setConvocatoriaDrawerDocs(convocatoriaPublicar);
          }
        }}
        onPublicada={manejarPublicada}
      />
    </div>
  );
}

export function ConvocatoriasView() {
  return (
    <PermissionGate
      permission="convocatorias:leer"
      fallback={
        <EmptyState
          icon={<ShieldAlert className="h-5 w-5 text-[#D97706]" />}
          title="Acceso restringido a Gestión de Convocatorias"
          description="Tu cuenta no tiene permisos administrativos para gestionar convocatorias de becas."
        />
      }
    >
      <ConvocatoriasContenido />
    </PermissionGate>
  );
}
