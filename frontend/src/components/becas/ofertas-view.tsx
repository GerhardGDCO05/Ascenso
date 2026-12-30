"use client";

import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  AlertTriangle,
  Info,
  Loader2,
  Mail,
  Plus,
  RefreshCw,
  Search,
} from "lucide-react";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_ETIQUETA_BECA,
} from "@/components/becas/campos-beca";
import { OfertaDetalleDrawer } from "@/components/becas/oferta-detalle-drawer";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  estaOfertaVencida,
  formatearFecha,
  formatearMonedaUsd,
  obtenerDiasRestantes,
} from "@/lib/api/ms-becas/formatters";
import {
  anularOferta,
  consultarOfertas,
  obtenerOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type {
  OfertaBecaDto,
  OfertaResumenDto,
  PaginaOfertasDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const TAMANO_PAGINA = 10;
const MIN_JUSTIFICACION_ANULAR = 10;
const MAX_JUSTIFICACION_ANULAR = 1000;

const TABS_ESTADO: ReadonlyArray<{ value: string; label: string }> = [
  { value: "", label: "Todas" },
  { value: "PENDIENTE_RESPUESTA", label: "Pendientes" },
  { value: "ACEPTADA", label: "Aceptadas" },
  { value: "RECHAZADA_POR_POSTULANTE", label: "Rechazadas" },
  { value: "EXPIRADA", label: "Expiradas" },
  { value: "ANULADA_POR_COORDINACION", label: "Anuladas" },
];

function subtituloVencimiento(oferta: OfertaResumenDto): {
  texto: string;
  clase: string;
} {
  if (oferta.estado === "PENDIENTE_RESPUESTA") {
    if (estaOfertaVencida(oferta.fechaVencimientoAceptacion)) {
      return { texto: "Plazo vencido", clase: "text-[#B91C1C]" };
    }
    const dias = obtenerDiasRestantes(oferta.fechaVencimientoAceptacion);
    if (dias === null) return { texto: "", clase: "text-[#64748B]" };
    if (dias < 0) return { texto: "Plazo vencido", clase: "text-[#B91C1C]" };
    if (dias === 0) return { texto: "Vence hoy", clase: "text-[#B91C1C]" };
    return {
      texto: `en ${dias} ${dias === 1 ? "día" : "días"}`,
      clase: dias <= 5 ? "text-[#B91C1C]" : "text-[#C2410C]",
    };
  }
  if (oferta.estado === "ACEPTADA" && oferta.fechaRespuesta) {
    return {
      texto: `Aceptada el ${formatearFecha(oferta.fechaRespuesta)}`,
      clase: "text-[#15803D]",
    };
  }
  if (oferta.estado === "RECHAZADA_POR_POSTULANTE" && oferta.fechaRespuesta) {
    return {
      texto: `Rechazada el ${formatearFecha(oferta.fechaRespuesta)}`,
      clase: "text-[#B91C1C]",
    };
  }
  if (oferta.estado === "ANULADA_POR_COORDINACION" && oferta.fechaRespuesta) {
    return {
      texto: `Anulada el ${formatearFecha(oferta.fechaRespuesta)}`,
      clase: "text-[#64748B]",
    };
  }
  return { texto: "", clase: "text-[#64748B]" };
}

export function OfertasView() {
  const router = useRouter();
  const { esAdminBeca, esUsuarioExternoPortal, puedeAccederPanelBecas, cargandoSesion } =
    usePermisosBeca();

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      router.replace("/mis-ofertas");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const [busquedaInput, setBusquedaInput] = useState("");
  const [busquedaAplicada, setBusquedaAplicada] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState("");
  const [pagina, setPagina] = useState(1);

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [errorCatalogos, setErrorCatalogos] = useState<string | null>(null);

  const [datos, setDatos] = useState<PaginaOfertasDto | null>(null);
  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [drawerAbierto, setDrawerAbierto] = useState(false);
  const [ofertaSeleccionada, setOfertaSeleccionada] = useState<OfertaResumenDto | null>(null);
  const [ofertaDetalle, setOfertaDetalle] = useState<OfertaBecaDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const [modalAnularAbierto, setModalAnularAbierto] = useState(false);
  const [justificacion, setJustificacion] = useState("");
  const [justificacionTocada, setJustificacionTocada] = useState(false);
  const [anulando, setAnulando] = useState(false);
  const [errorAnular, setErrorAnular] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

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
        `No se pudo cargar el catálogo de ${fallos.join(" y ")}. Algunos filtros o nombres podrían no estar disponibles.`,
      );
    }
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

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

  const cargarLista = useCallback(async () => {
    if (cargandoSesion || esUsuarioExternoPortal || !puedeAccederPanelBecas) {
      setCargando(false);
      return;
    }
    setCargando(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarOfertas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busquedaAplicada || undefined,
        programaBecaId: programaFiltro || undefined,
        periodoAcademicoId: periodoFiltro || undefined,
        estado: estadoFiltro || undefined,
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [
    cargandoSesion,
    esUsuarioExternoPortal,
    puedeAccederPanelBecas,
    pagina,
    busquedaAplicada,
    programaFiltro,
    periodoFiltro,
    estadoFiltro,
  ]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const ofertas = useMemo(() => datos?.items ?? [], [datos]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    ofertas.forEach((o) => {
      if (o.nombrePrograma && !mapa.has(o.programaBecaId)) {
        mapa.set(o.programaBecaId, o.nombrePrograma);
      }
    });
    return mapa;
  }, [programas, ofertas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaPeriodosCorto = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    mapaProgramas.forEach((v, k) => mapa.set(k, v));
    mapaPeriodos.forEach((v, k) => mapa.set(k, v));
    ofertas.forEach((o) => {
      mapa.set(o.ofertaId, referenciaBeca(o));
      mapa.set(o.becaId, referenciaBeca(o));
    });
    return mapa;
  }, [mapaProgramas, mapaPeriodos, ofertas]);

  const abrirDetalle = useCallback(async (oferta: OfertaResumenDto) => {
    setOfertaSeleccionada(oferta);
    setOfertaDetalle(null);
    setErrorDetalle(null);
    setDrawerAbierto(true);
    setCargandoDetalle(true);
    try {
      const data = await obtenerOferta(oferta.ofertaId);
      setOfertaDetalle(data);
    } catch (err) {
      setErrorDetalle(err);
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  const errorJustificacionEnVivo = useMemo(() => {
    const limpio = justificacion.trim();
    if (!limpio) {
      return justificacionTocada ? "La justificación es obligatoria." : null;
    }
    if (limpio.length < MIN_JUSTIFICACION_ANULAR) {
      return `Faltan ${MIN_JUSTIFICACION_ANULAR - limpio.length} caracteres para completar el mínimo de ${MIN_JUSTIFICACION_ANULAR}.`;
    }
    if (limpio.length > MAX_JUSTIFICACION_ANULAR) {
      return `La justificación no puede superar ${MAX_JUSTIFICACION_ANULAR} caracteres.`;
    }
    return null;
  }, [justificacion, justificacionTocada]);

  const puedeConfirmarAnulacion =
    !anulando &&
    justificacion.trim().length >= MIN_JUSTIFICACION_ANULAR &&
    justificacion.trim().length <= MAX_JUSTIFICACION_ANULAR;

  async function manejarAnular(event: FormEvent) {
    event.preventDefault();
    setJustificacionTocada(true);
    const limpio = justificacion.trim();
    if (
      !ofertaSeleccionada ||
      limpio.length < MIN_JUSTIFICACION_ANULAR ||
      limpio.length > MAX_JUSTIFICACION_ANULAR
    ) {
      return;
    }

    setAnulando(true);
    setErrorAnular(null);
    try {
      await anularOferta(ofertaSeleccionada.ofertaId, { justificacion: limpio });
      const codigo = referenciaBeca(ofertaSeleccionada);
      setModalAnularAbierto(false);
      setJustificacion("");
      setJustificacionTocada(false);
      setMensajeExito(`Oferta anulada correctamente para ${codigo}.`);
      const [detalleActualizado] = await Promise.all([
        obtenerOferta(ofertaSeleccionada.ofertaId).catch(() => null),
        cargarLista(),
      ]);
      if (detalleActualizado) {
        setOfertaDetalle(detalleActualizado);
      }
    } catch (err) {
      setErrorAnular(err);
    } finally {
      setAnulando(false);
    }
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );
  const errorDetalleHumanizado = useMemo(
    () => (errorDetalle ? humanizarErrorServidor(errorDetalle, mapaNombresErrores) : null),
    [errorDetalle, mapaNombresErrores],
  );
  const errorAnularHumanizado = useMemo(
    () => (errorAnular ? humanizarErrorServidor(errorAnular, mapaNombresErrores) : null),
    [errorAnular, mapaNombresErrores],
  );

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Ofertas de Beca
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Supervisa ofertas emitidas, vencimientos y respuestas de postulantes seleccionados.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => void cargarLista()}
            disabled={cargando}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
          {esAdminBeca && (
            <Link href="/becas/otorgamiento" className={CLASE_BOTON_PRIMARIO}>
              <Plus className="h-4 w-4" />
              Emitir oferta
            </Link>
          )}
        </div>
      </section>

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {!cargandoSesion && !esAdminBeca && (
        <div className="flex items-start gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E3A8A]">
          <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
          <p className="leading-relaxed">
            Esta sección es de solo lectura para tu cuenta. La emisión y anulación de ofertas están
            restringidas a Coordinación y Dirección.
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

      {/* Filtros */}
      <section className="space-y-3 rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)]">
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="search"
              aria-label="Buscar oferta"
              value={busquedaInput}
              onChange={(event) => setBusquedaInput(event.target.value)}
              placeholder="Buscar por código de beca, cédula o programa..."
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
        </div>

        <div className="flex flex-wrap items-center gap-1.5" role="tablist" aria-label="Filtrar por estado">
          {TABS_ESTADO.map((tab) => {
            const activo = estadoFiltro === tab.value;
            return (
              <button
                key={tab.label}
                type="button"
                role="tab"
                aria-selected={activo}
                onClick={() => {
                  setEstadoFiltro(tab.value);
                  setPagina(1);
                }}
                className={`rounded-full border px-3 py-1 text-xs font-semibold transition-colors ${
                  activo
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                    : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                }`}
              >
                {tab.label}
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

      {/* Tabla paginada */}
      {ofertas.length === 0 && Boolean(errorLista) ? null : (
        <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          {cargando ? (
            <div className="space-y-3 p-4">
              <Skeleton className="h-9 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
            </div>
          ) : ofertas.length === 0 ? (
            <div className="p-6">
              {!cargandoSesion && !esAdminBeca ? (
                <EmptyState
                  icon={<Info className="h-5 w-5" />}
                  title="Tu cuenta no tiene alcance para consultar ofertas"
                  description="Para revisar las ofertas emitidas necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
                />
              ) : (
                <EmptyState
                  icon={<Mail className="h-5 w-5" />}
                  title="No se encontraron ofertas de beca"
                  description="Ajusta los filtros de búsqueda, programa, periodo o estado para consultar otras ofertas."
                />
              )}
            </div>
          ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-xs">
                <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                  <tr>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Documento</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Referencia y programa</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Periodo</th>
                    <th className="whitespace-nowrap px-4 py-3 text-right font-bold">
                      Monto por periodo
                    </th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Vencimiento</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Estado</th>
                    <th className="whitespace-nowrap px-4 py-3 text-right font-bold">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                  {ofertas.map((item) => {
                    const subtitulo = subtituloVencimiento(item);
                    const nombrePrograma =
                      item.nombrePrograma ??
                      mapaProgramas.get(item.programaBecaId) ??
                      "Programa de beca";
                    const periodoEtiqueta =
                      mapaPeriodosCorto.get(item.periodoAcademicoId) ?? "Periodo";

                    return (
                      <tr key={item.ofertaId} className="hover:bg-[#F8FAFC]">
                        <td className="whitespace-nowrap px-4 py-3.5 font-semibold text-[#0F172A]">
                          {item.numeroDocumentoEstudiante}
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="font-mono text-xs font-bold text-[#0F172A]">
                            {codigoVisible(item.codigoBeca) || `Emitida el ${formatearFecha(item.fechaEmision)}`}
                          </div>
                          <div className="text-[11px] text-[#64748B]">{nombrePrograma}</div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-[#334155]">
                          {periodoEtiqueta}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right">
                          <div className="font-semibold text-[#0F172A] tabular-nums">
                            {formatearMonedaUsd(item.montoOfertaPorPeriodo)}
                          </div>
                          <div className="text-[11px] text-[#64748B]">
                            {item.duracionPeriodos}{" "}
                            {item.duracionPeriodos === 1 ? "periodo" : "periodos"}
                          </div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <div className="text-[#0F172A]">
                            {formatearFecha(item.fechaVencimientoAceptacion)}
                          </div>
                          {subtitulo.texto && (
                            <div className={`text-[11px] font-medium ${subtitulo.clase}`}>
                              {subtitulo.texto}
                            </div>
                          )}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <Badge variant={varianteEstado(item.estado)} dot>
                            {etiquetaCodigo(item.estado)}
                          </Badge>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right">
                          <button
                            type="button"
                            onClick={() => void abrirDetalle(item)}
                            className={CLASE_BOTON_SECUNDARIO}
                          >
                            Ver detalle
                          </button>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            {datos && (
              <Pagination
                pagina={datos.pagina}
                tamanoPagina={datos.tamanoPagina}
                totalRegistros={datos.totalRegistros}
                onChangePagina={setPagina}
                etiquetaEntidad="ofertas"
              />
            )}
          </>
        )}
      </section>
      )}

      <OfertaDetalleDrawer
        open={drawerAbierto}
        onClose={() => setDrawerAbierto(false)}
        oferta={ofertaDetalle}
        resumen={ofertaSeleccionada}
        cargando={cargandoDetalle}
        error={errorDetalleHumanizado}
        onDismissError={() => setErrorDetalle(null)}
        nombrePrograma={
          ofertaSeleccionada
            ? (ofertaSeleccionada.nombrePrograma ??
              mapaProgramas.get(ofertaSeleccionada.programaBecaId))
            : undefined
        }
        nombrePeriodo={
          ofertaSeleccionada
            ? mapaPeriodos.get(ofertaSeleccionada.periodoAcademicoId)
            : undefined
        }
        documentoEstudiante={ofertaSeleccionada?.numeroDocumentoEstudiante}
        puedeAnular={esAdminBeca}
        onSolicitarAnular={() => {
          setJustificacion("");
          setJustificacionTocada(false);
          setErrorAnular(null);
          setModalAnularAbierto(true);
        }}
        mostrarEnlaceBeca
      />

      <Modal
        open={modalAnularAbierto}
        onClose={() => {
          if (!anulando) setModalAnularAbierto(false);
        }}
        title="Anular oferta de beca"
        subtitle={
          ofertaSeleccionada
            ? `${referenciaBeca(ofertaSeleccionada)} · ${ofertaSeleccionada.nombrePrograma ?? "Programa de beca"}`
            : undefined
        }
        eyebrow="Acción irreversible"
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorAnularHumanizado) && (
              <ProblemAlert
                error={errorAnularHumanizado}
                onDismiss={() => setErrorAnular(null)}
                ocultarMetadatosTecnicos
              />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setModalAnularAbierto(false)}
                disabled={anulando}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-anular-oferta-equipo"
                disabled={!puedeConfirmarAnulacion}
                className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#B91C1C] disabled:opacity-60"
              >
                {anulando && <Loader2 className="h-4 w-4 animate-spin" />}
                Confirmar anulación
              </button>
            </div>
          </div>
        }
      >
        <form
          id="form-anular-oferta-equipo"
          noValidate
          onSubmit={(event) => void manejarAnular(event)}
          className="space-y-4"
        >
          <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs text-[#991B1B]">
            Esta acción es irreversible: cerrará la oferta pendiente y la beca asociada. Se
            requiere verificación en dos pasos (2FA) activa.
          </div>

          <div>
            <div className="flex items-center justify-between gap-2">
              <label className={CLASE_ETIQUETA_BECA} htmlFor="justificacion-anulacion-oferta">
                Justificación de anulación <span className="text-[#EF4444]">*</span>
              </label>
              <span className="text-[11px] text-[#64748B] tabular-nums">
                {justificacion.length} / {MAX_JUSTIFICACION_ANULAR}
              </span>
            </div>
            <textarea
              id="justificacion-anulacion-oferta"
              value={justificacion}
              onChange={(event) => {
                setJustificacion(event.target.value);
                if (!justificacionTocada) setJustificacionTocada(true);
                if (errorAnular) setErrorAnular(null);
              }}
              onBlur={() => setJustificacionTocada(true)}
              placeholder="Describe la razón institucional de la anulación (entre 10 y 1000 caracteres)."
              aria-invalid={Boolean(errorJustificacionEnVivo)}
              className={`${CLASE_AREA_BECA} ${
                errorJustificacionEnVivo
                  ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15"
                  : ""
              }`}
            />
            {errorJustificacionEnVivo ? (
              <p className="mt-1 text-xs text-[#DC2626]">{errorJustificacionEnVivo}</p>
            ) : (
              <p className="mt-1 text-[11px] text-[#64748B]">
                Mínimo {MIN_JUSTIFICACION_ANULAR} y máximo {MAX_JUSTIFICACION_ANULAR} caracteres.
              </p>
            )}
          </div>
        </form>
      </Modal>
    </div>
  );
}
