"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import {
  AlertTriangle,
  ClipboardCheck,
  Info,
  Loader2,
  RefreshCw,
  Search,
  Send,
} from "lucide-react";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
} from "@/components/becas/campos-beca";
import { OfertaDetalleDrawer } from "@/components/becas/oferta-detalle-drawer";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import { formatearFecha, formatearFechaHora } from "@/lib/api/ms-becas/formatters";
import {
  consultarOfertas,
  emitirOferta,
  obtenerOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type { OfertaBecaDto, OfertaResumenDto } from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import type { EstadoPostulacionCodigo } from "@/lib/api/ms-pos/postulante.types";
import { listarPostulacionesEquipo } from "@/lib/api/ms-pos/revision-postulaciones.service";
import type { PostulacionEquipoResumenDto } from "@/lib/api/ms-pos/revision-postulaciones.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const TAMANO_PAGINA = 10;

const ETIQUETAS_ESTADO_POSTULACION: Record<EstadoPostulacionCodigo, string> = {
  OTORGADA: "Otorgada",
  EN_EVALUACION: "En evaluación",
  EN_VERIFICACION: "En verificación",
  RECIBIDA: "Recibida",
  NO_ELEGIBLE: "No elegible",
  RECHAZADA: "Rechazada",
  RETIRADA: "Retirada",
};

function varianteEstadoPostulacion(estado: EstadoPostulacionCodigo): BadgeVariant {
  if (estado === "OTORGADA") return "success";
  if (estado === "EN_EVALUACION" || estado === "EN_VERIFICACION" || estado === "RECIBIDA") {
    return "info";
  }
  if (estado === "NO_ELEGIBLE" || estado === "RECHAZADA") {
    return "danger";
  }
  return "neutral";
}

export function OtorgamientoView() {
  const router = useRouter();
  const { esAdminBeca, esUsuarioExternoPortal, puedeAccederPanelBecas, cargandoSesion } =
    usePermisosBeca();

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      router.replace("/mis-becas");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const [busquedaInput, setBusquedaInput] = useState("");
  const [busquedaAplicada, setBusquedaAplicada] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<EstadoPostulacionCodigo | "">("EN_EVALUACION");
  const [pagina, setPagina] = useState(1);

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [errorCatalogos, setErrorCatalogos] = useState<string | null>(null);

  const [postulaciones, setPostulaciones] = useState<PostulacionEquipoResumenDto[]>([]);
  const [totalPostulaciones, setTotalPostulaciones] = useState(0);
  const [ofertas, setOfertas] = useState<OfertaResumenDto[]>([]);
  const [errorOfertas, setErrorOfertas] = useState(false);

  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [postulacionAEmitir, setPostulacionAEmitir] =
    useState<PostulacionEquipoResumenDto | null>(null);
  const [emitiendo, setEmitiendo] = useState(false);
  const [errorEmitir, setErrorEmitir] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [drawerAbierto, setDrawerAbierto] = useState(false);
  const [ofertaResumenDrawer, setOfertaResumenDrawer] = useState<OfertaResumenDto | null>(null);
  const [postulacionDrawer, setPostulacionDrawer] =
    useState<PostulacionEquipoResumenDto | null>(null);
  const [ofertaDetalleDrawer, setOfertaDetalleDrawer] = useState<OfertaBecaDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const cargarCatalogos = useCallback(async () => {
    setErrorCatalogos(null);
    const [resProgramas, resPeriodos] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 50 }),
      listarPeriodosAcademicos(),
    ]);

    const fallos: string[] = [];
    if (resProgramas.status === "fulfilled") {
      setProgramas(resProgramas.value.items);
    } else {
      fallos.push("programas");
    }
    if (resPeriodos.status === "fulfilled") {
      setPeriodos(resPeriodos.value);
    } else {
      fallos.push("periodos académicos");
    }

    if (fallos.length > 0) {
      setErrorCatalogos(
        `No se pudo cargar el catálogo de ${fallos.join(" y ")}. Algunos nombres podrían mostrarse como texto genérico.`,
      );
    }
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  // Debounce suave para la búsqueda textual
  useEffect(() => {
    const timer = window.setTimeout(() => {
      const limpio = busquedaInput.trim();
      setBusquedaAplicada((prev) => {
        if (prev === limpio) return prev;
        setPagina(1);
        return limpio;
      });
    }, 350);
    return () => window.clearTimeout(timer);
  }, [busquedaInput]);

  const usaFiltroLocal = Boolean(programaFiltro || periodoFiltro);

  const cargarDatos = useCallback(async () => {
    if (cargandoSesion || esUsuarioExternoPortal || !puedeAccederPanelBecas) {
      setCargando(false);
      return;
    }
    setCargando(true);
    setErrorLista(null);
    setErrorOfertas(false);
    try {
      const [resPost, resOfertas] = await Promise.allSettled([
        listarPostulacionesEquipo({
          estado: estadoFiltro,
          busqueda: busquedaAplicada || undefined,
          pagina: usaFiltroLocal ? 1 : pagina,
          tamanioPagina: usaFiltroLocal ? 50 : TAMANO_PAGINA,
        }),
        consultarOfertas({ pagina: 1, tamanoPagina: 50 }),
      ]);

      if (resPost.status === "rejected") {
        throw resPost.reason;
      }

      setPostulaciones(resPost.value.elementos);
      setTotalPostulaciones(resPost.value.totalElementos);

      if (resOfertas.status === "fulfilled") {
        setOfertas(resOfertas.value.items);
        setErrorOfertas(false);
      } else {
        setOfertas([]);
        setErrorOfertas(true);
      }
    } catch (err) {
      setPostulaciones([]);
      setTotalPostulaciones(0);
      setOfertas([]);
      setErrorOfertas(false);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [
    cargandoSesion,
    esUsuarioExternoPortal,
    puedeAccederPanelBecas,
    estadoFiltro,
    busquedaAplicada,
    pagina,
    usaFiltroLocal,
  ]);

  useEffect(() => {
    void cargarDatos();
  }, [cargarDatos]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => {
      mapa.set(p.id, p.nombre);
    });
    ofertas.forEach((o) => {
      if (o.nombrePrograma && !mapa.has(o.programaBecaId)) {
        mapa.set(o.programaBecaId, o.nombrePrograma);
      }
    });
    return mapa;
  }, [programas, ofertas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => {
      mapa.set(p.id, `${p.codigo} · ${p.nombre}`);
    });
    return mapa;
  }, [periodos]);

  const mapaOfertasPorPostulacion = useMemo(() => {
    const mapa = new Map<string, OfertaResumenDto>();
    ofertas.forEach((o) => {
      const previa = mapa.get(o.postulacionId);
      if (
        !previa ||
        new Date(o.fechaEmision).getTime() > new Date(previa.fechaEmision).getTime()
      ) {
        mapa.set(o.postulacionId, o);
      }
    });
    return mapa;
  }, [ofertas]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    mapaProgramas.forEach((v, k) => mapa.set(k, v));
    mapaPeriodos.forEach((v, k) => mapa.set(k, v));
    postulaciones.forEach((p) => {
      mapa.set(p.id, textoVisible(p.codigoPostulacion, "Postulación"));
      mapa.set(p.postulanteId, p.nombrePostulante);
    });
    ofertas.forEach((o) => {
      mapa.set(o.ofertaId, referenciaBeca(o));
      mapa.set(o.becaId, referenciaBeca(o));
    });
    return mapa;
  }, [mapaProgramas, mapaPeriodos, postulaciones, ofertas]);

  const postulacionesFiltradas = useMemo(() => {
    if (!usaFiltroLocal) return postulaciones;
    return postulaciones.filter((item) => {
      if (programaFiltro && item.programaBecaId !== programaFiltro) return false;
      if (periodoFiltro && item.periodoAcademicoId !== periodoFiltro) return false;
      return true;
    });
  }, [postulaciones, usaFiltroLocal, programaFiltro, periodoFiltro]);

  const filasVisibles = useMemo(() => {
    if (!usaFiltroLocal) return postulacionesFiltradas;
    const inicio = (pagina - 1) * TAMANO_PAGINA;
    return postulacionesFiltradas.slice(inicio, inicio + TAMANO_PAGINA);
  }, [postulacionesFiltradas, usaFiltroLocal, pagina]);

  const totalVisible = usaFiltroLocal ? postulacionesFiltradas.length : totalPostulaciones;

  const abrirDetalleOferta = useCallback(
    async (ofertaId: string, resumen?: OfertaResumenDto | null, post?: PostulacionEquipoResumenDto | null) => {
      setOfertaResumenDrawer(resumen ?? null);
      setPostulacionDrawer(post ?? null);
      setOfertaDetalleDrawer(null);
      setErrorDetalle(null);
      setDrawerAbierto(true);
      setCargandoDetalle(true);
      try {
        const data = await obtenerOferta(ofertaId);
        setOfertaDetalleDrawer(data);
      } catch (err) {
        setErrorDetalle(err);
      } finally {
        setCargandoDetalle(false);
      }
    },
    [],
  );

  async function manejarConfirmarEmision() {
    if (!postulacionAEmitir) return;
    setEmitiendo(true);
    setErrorEmitir(null);
    try {
      const resultado = await emitirOferta({ postulacionId: postulacionAEmitir.id });
      const postEmitida = postulacionAEmitir;
      setPostulacionAEmitir(null);
      setMensajeExito(
        `Oferta emitida correctamente para ${postEmitida.nombrePostulante} (${textoVisible(postEmitida.codigoPostulacion, "Postulación")}). Fecha límite de aceptación: ${formatearFechaHora(resultado.fechaVencimientoAceptacion)}.`,
      );
      await cargarDatos();
      await abrirDetalleOferta(resultado.ofertaId, null, postEmitida);
    } catch (err) {
      setErrorEmitir(err);
    } finally {
      setEmitiendo(false);
    }
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );
  const errorEmitirHumanizado = useMemo(
    () => (errorEmitir ? humanizarErrorServidor(errorEmitir, mapaNombresErrores) : null),
    [errorEmitir, mapaNombresErrores],
  );
  const errorDetalleHumanizado = useMemo(
    () => (errorDetalle ? humanizarErrorServidor(errorDetalle, mapaNombresErrores) : null),
    [errorDetalle, mapaNombresErrores],
  );

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Otorgamiento de Becas
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Revisa las postulaciones seleccionadas y emite su carta oficial de oferta en un solo
            paso.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarDatos()}
          disabled={cargando}
          className={CLASE_BOTON_SECUNDARIO}
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
          Actualizar
        </button>
      </section>

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {!cargandoSesion && !esAdminBeca && (
        <div className="flex items-start gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E3A8A]">
          <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
          <p className="leading-relaxed">
            Esta sección es de solo lectura para tu cuenta. La emisión de ofertas está restringida
            a Coordinación y Dirección.
          </p>
        </div>
      )}

      {errorCatalogos && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
          <span className="inline-flex items-center gap-2">
            <AlertTriangle className="h-4 w-4 shrink-0 text-[#D97706]" />
            {errorCatalogos}
          </span>
          <button
            type="button"
            onClick={() => void cargarCatalogos()}
            className="font-semibold text-[#B45309] hover:underline"
          >
            Reintentar
          </button>
        </div>
      )}

      {/* Barra de filtros */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)]">
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="search"
              aria-label="Buscar postulación"
              value={busquedaInput}
              onChange={(event) => setBusquedaInput(event.target.value)}
              placeholder="Buscar por postulante, cédula o código de postulación..."
              className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
            />
          </div>

          <select
            aria-label="Filtrar por programa"
            value={programaFiltro}
            onChange={(event) => {
              setProgramaFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs text-[#475569] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
          >
            <option value="">Todos los programas</option>
            {programas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
          </select>

          <select
            aria-label="Filtrar por periodo académico"
            value={periodoFiltro}
            onChange={(event) => {
              setPeriodoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs text-[#475569] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
          >
            <option value="">Todos los periodos</option>
            {periodos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.codigo} · {p.nombre}
              </option>
            ))}
          </select>

          <select
            aria-label="Filtrar por estado de postulación"
            value={estadoFiltro}
            onChange={(event) => {
              setEstadoFiltro(event.target.value as EstadoPostulacionCodigo | "");
              setPagina(1);
            }}
            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs text-[#475569] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
          >
            <option value="EN_EVALUACION">En evaluación (listas para oferta)</option>
            <option value="OTORGADA">Otorgadas (con oferta emitida)</option>
            <option value="">Todos los estados</option>
          </select>
        </div>
        {usaFiltroLocal && totalPostulaciones > 50 && (
          <p className="mt-2.5 text-[11px] text-[#64748B]">
            El filtro por programa o periodo se aplica sobre las primeras 50 postulaciones de la
            búsqueda actual.
          </p>
        )}
      </section>

      {errorOfertas && esAdminBeca && postulaciones.length > 0 && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
          <span className="inline-flex items-center gap-2">
            <AlertTriangle className="h-4 w-4 shrink-0 text-[#D97706]" />
            No pudimos verificar las ofertas ya emitidas. La emisión temporalmente se deshabilitó
            para evitar duplicados.
          </span>
          <button
            type="button"
            onClick={() => void cargarDatos()}
            className="font-semibold text-[#B45309] hover:underline"
          >
            Reintentar
          </button>
        </div>
      )}

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setErrorLista(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {/* Tabla principal */}
      {filasVisibles.length === 0 && Boolean(errorLista) ? null : (
        <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          {cargando ? (
            <div className="space-y-3 p-4">
              <Skeleton className="h-9 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
            </div>
          ) : filasVisibles.length === 0 ? (
            <div className="p-6">
              {!cargandoSesion &&
              !esAdminBeca &&
              !busquedaAplicada &&
              !programaFiltro &&
              !periodoFiltro ? (
                <EmptyState
                  icon={<Info className="h-5 w-5" />}
                  title="Tu cuenta no tiene alcance para consultar otorgamientos"
                  description="Para ver postulaciones listas para otorgamiento necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
                />
              ) : (
                <EmptyState
                  icon={<ClipboardCheck className="h-5 w-5" />}
                  title="No se encontraron postulaciones"
                  description="Ajusta el filtro de estado, programa, periodo o búsqueda para revisar otras postulaciones."
                />
              )}
            </div>
          ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-xs">
                <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                  <tr>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Postulante</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">
                      Postulación y programa
                    </th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Estado postulación</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">
                      Estado de otorgamiento
                    </th>
                    <th className="whitespace-nowrap px-4 py-3 text-right font-bold">Acción</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                  {filasVisibles.map((item) => {
                    const ofertaAsociada = mapaOfertasPorPostulacion.get(item.id);
                    const nombrePrograma =
                      mapaProgramas.get(item.programaBecaId) ?? "Programa de beca";
                    const nombrePeriodo =
                      mapaPeriodos.get(item.periodoAcademicoId) ?? "Periodo académico";

                    return (
                      <tr key={item.id} className="hover:bg-[#F8FAFC]">
                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {item.nombrePostulante}
                          </div>
                          <div className="text-[11px] text-[#64748B]">
                            {item.documentoIdentidad}
                          </div>
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="font-mono text-xs font-bold text-[#0F172A]">
                            {textoVisible(item.codigoPostulacion, "Postulación")}
                          </div>
                          <div className="text-[11px] text-[#475569]">{nombrePrograma}</div>
                          <div className="text-[11px] text-[#64748B]">{nombrePeriodo}</div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <Badge variant={varianteEstadoPostulacion(item.estado)} dot>
                            {ETIQUETAS_ESTADO_POSTULACION[item.estado] ??
                              etiquetaCodigo(item.estado)}
                          </Badge>
                          <div className="mt-1 text-[11px] text-[#64748B]">
                            Enviada el {formatearFecha(item.fechaEnvio)}
                          </div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          {ofertaAsociada ? (
                            <div className="space-y-1">
                              <Badge variant={varianteEstado(ofertaAsociada.estado)} dot>
                                {etiquetaCodigo(ofertaAsociada.estado)}
                              </Badge>
                              <div className="font-mono text-[11px] text-[#64748B]">
                                {codigoVisible(ofertaAsociada.codigoBeca) || "Oferta emitida"}
                              </div>
                            </div>
                          ) : errorOfertas && item.estado === "EN_EVALUACION" ? (
                            <Badge variant="neutral" dot>
                              Sin verificar
                            </Badge>
                          ) : item.estado === "EN_EVALUACION" ? (
                            <Badge variant="info" dot>
                              Lista para oferta
                            </Badge>
                          ) : item.estado === "OTORGADA" ? (
                            <Badge variant="success" dot>
                              Otorgada
                            </Badge>
                          ) : (
                            <span className="text-[#94A3B8]">Sin oferta</span>
                          )}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right">
                          {ofertaAsociada ? (
                            <button
                              type="button"
                              onClick={() =>
                                void abrirDetalleOferta(
                                  ofertaAsociada.ofertaId,
                                  ofertaAsociada,
                                  item,
                                )
                              }
                              className={CLASE_BOTON_SECUNDARIO}
                            >
                              Ver oferta
                            </button>
                          ) : item.estado === "EN_EVALUACION" && esAdminBeca ? (
                            <button
                              type="button"
                              disabled={errorOfertas}
                              title={
                                errorOfertas
                                  ? "No se pudo verificar si ya existe una oferta emitida. Reintenta antes de emitir."
                                  : undefined
                              }
                              onClick={() => {
                                setErrorEmitir(null);
                                setPostulacionAEmitir(item);
                              }}
                              className={`${CLASE_BOTON_PRIMARIO} h-9 px-3.5 text-xs disabled:opacity-50`}
                            >
                              <Send className="h-3.5 w-3.5" />
                              Emitir oferta
                            </button>
                          ) : (
                            <span className="text-[#94A3B8]">—</span>
                          )}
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
              totalRegistros={totalVisible}
              onChangePagina={setPagina}
              etiquetaEntidad="postulaciones"
            />
          </>
        )}
      </section>
      )}

      {/* Modal confirmar emisión */}
      <Modal
        open={postulacionAEmitir !== null}
        onClose={() => {
          if (!emitiendo) setPostulacionAEmitir(null);
        }}
        title="Confirmar emisión de oferta de beca"
        subtitle={
          postulacionAEmitir
            ? `${postulacionAEmitir.nombrePostulante} · ${textoVisible(postulacionAEmitir.codigoPostulacion, "Postulación")}`
            : undefined
        }
        eyebrow="Otorgamiento"
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorEmitirHumanizado) && (
              <ProblemAlert
                error={errorEmitirHumanizado}
                onDismiss={() => setErrorEmitir(null)}
                ocultarMetadatosTecnicos
              />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setPostulacionAEmitir(null)}
                disabled={emitiendo}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void manejarConfirmarEmision()}
                disabled={emitiendo}
                className={CLASE_BOTON_PRIMARIO}
              >
                {emitiendo ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Send className="h-4 w-4" />
                )}
                Emitir carta y enviar oferta
              </button>
            </div>
          </div>
        }
      >
        {postulacionAEmitir && (
          <div className="space-y-4">
            <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
              <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                Beneficiario seleccionado
              </p>
              <p className="mt-1 text-sm font-bold text-[#0F172A]">
                {postulacionAEmitir.nombrePostulante} · {postulacionAEmitir.documentoIdentidad}
              </p>
              <p className="mt-0.5 text-xs text-[#475569]">
                {mapaProgramas.get(postulacionAEmitir.programaBecaId) ?? "Programa de beca"}
              </p>
              <p className="mt-0.5 text-xs text-[#64748B]">
                {mapaPeriodos.get(postulacionAEmitir.periodoAcademicoId) ?? "Periodo académico"}
              </p>
            </div>

            <div className="flex items-start gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-3 text-xs text-[#9A3412]">
              <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#EA580C]" />
              <p className="leading-relaxed">
                Al confirmar, el sistema verificará que la postulación siga siendo adjudicable,
                reservará el presupuesto correspondiente y generará la carta oficial de oferta. Esta
                acción requiere verificación en dos pasos (2FA) activa.
              </p>
            </div>
          </div>
        )}
      </Modal>

      <OfertaDetalleDrawer
        open={drawerAbierto}
        onClose={() => setDrawerAbierto(false)}
        oferta={ofertaDetalleDrawer}
        resumen={ofertaResumenDrawer}
        cargando={cargandoDetalle}
        error={errorDetalleHumanizado}
        onDismissError={() => setErrorDetalle(null)}
        nombrePrograma={
          ofertaResumenDrawer
            ? (ofertaResumenDrawer.nombrePrograma ??
              mapaProgramas.get(ofertaResumenDrawer.programaBecaId))
            : postulacionDrawer
              ? mapaProgramas.get(postulacionDrawer.programaBecaId)
              : undefined
        }
        nombrePeriodo={
          ofertaResumenDrawer
            ? mapaPeriodos.get(ofertaResumenDrawer.periodoAcademicoId)
            : postulacionDrawer
              ? mapaPeriodos.get(postulacionDrawer.periodoAcademicoId)
              : undefined
        }
        nombrePostulante={postulacionDrawer?.nombrePostulante}
        documentoEstudiante={
          postulacionDrawer?.documentoIdentidad ?? ofertaResumenDrawer?.numeroDocumentoEstudiante
        }
        mostrarEnlaceBeca
      />
    </div>
  );
}
