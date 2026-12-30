"use client";

import { textoVisible } from "@/lib/presentacion";
import { idDeRuta } from "@/lib/referencia-ruta";
import { codigoVisible, recordarBeca, ultimaBeca } from "@/lib/api/ms-becas/presentacion-beca";

import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
} from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import {
  AlertCircle,
  ArrowRight,
  CheckCircle2,
  Clock,
  Download,
  FileCheck2,
  FileText,
  GraduationCap,
  HeartHandshake,
  Info,
  Loader2,
  Lock,
  RefreshCw,
  Send,
  SlidersHorizontal,
  Upload,
  ShieldCheck,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
} from "@/components/becas/campos-beca";
import { MisBecasTramitesPanel } from "@/components/becas/mis-becas-tramites-panel";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  cargarCompromiso,
  consultarBecas,
  obtenerBeca,
} from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { textoVisibleBeca, validarPdfBeca } from "@/lib/api/ms-becas/http";
import type {
  BecaDto,
  BecaResumenDto,
  HistorialEstadoBecaDto,
} from "@/lib/api/ms-becas/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

type FiltroListaBecas = "TODAS" | "ACTIVAS" | "HISTORICAS";

const ESTADOS_VIGENTES = new Set(["OTORGADA", "ACTIVA", "SUSPENDIDA"]);
const ESTADOS_SOLO_LECTURA = new Set(["SUSPENDIDA", "RENOVADA", "CONCLUIDA", "REVOCADA"]);

function esBecaVigente(estado: string): boolean {
  return ESTADOS_VIGENTES.has(estado.toUpperCase());
}

function esBecaActiva(estado: string): boolean {
  return estado.toUpperCase() === "ACTIVA";
}

function requiereCargaCompromiso(beca: BecaResumenDto): boolean {
  if (!beca.requiereCompromisoFirmado || beca.compromisoFirmadoAprobado) {
    return false;
  }
  if (!esBecaActiva(beca.estado)) {
    return false;
  }
  if (!beca.compromisoId) {
    return false;
  }
  return (
    beca.estadoCompromiso === "PENDIENTE_CARGA" ||
    beca.estadoCompromiso === "RECHAZADO"
  );
}

function resumenEstadoDesembolsos(beca: BecaDto): {
  texto: string;
  clase: string;
} {
  const estado = beca.estado.toUpperCase();
  if (estado === "OTORGADA") {
    return { texto: "Pendiente de aceptación", clase: "text-[#1D4ED8]" };
  }
  if (estado === "SUSPENDIDA") {
    return { texto: "Suspendida", clase: "text-[#B45309]" };
  }
  if (estado === "RENOVADA" || estado === "CONCLUIDA" || estado === "REVOCADA") {
    return { texto: "Cerrada", clase: "text-[#64748B]" };
  }
  if (beca.habilitadaParaDesembolso) {
    return { texto: "Habilitada", clase: "text-[#15803D]" };
  }
  if (beca.requiereCompromisoFirmado && !beca.compromisoFirmadoAprobado) {
    return { texto: "Pendiente de compromiso", clase: "text-[#B45309]" };
  }
  return { texto: "No habilitada", clase: "text-[#475569]" };
}

function resumenEventoHistorial(evento: HistorialEstadoBecaDto): {
  titulo: string;
  transicion?: string;
  icono: "oferta" | "compromiso" | "activa" | "alerta" | "neutro";
} {
  const anterior =
    evento.tipoEntidad === "OFERTA_BECA"
      ? evento.estadoOfertaAnterior
      : evento.tipoEntidad === "COMPROMISO_BECARIO"
        ? evento.estadoCompromisoAnterior
        : evento.estadoBecaAnterior;
  const nuevo =
    evento.tipoEntidad === "OFERTA_BECA"
      ? evento.estadoOfertaNuevo
      : evento.tipoEntidad === "COMPROMISO_BECARIO"
        ? evento.estadoCompromisoNuevo
        : evento.estadoBecaNuevo;
  const transicion =
    anterior && nuevo && anterior !== nuevo
      ? `${etiquetaCodigo(anterior)} → ${etiquetaCodigo(nuevo)}`
      : undefined;

  if (evento.tipoEntidad === "OFERTA_BECA") {
    return {
      titulo: nuevo ? `Oferta ${etiquetaCodigo(nuevo).toLowerCase()}` : "Actualización de oferta",
      transicion,
      icono: nuevo === "ACEPTADA" ? "activa" : nuevo === "PENDIENTE_RESPUESTA" ? "oferta" : "alerta",
    };
  }
  if (evento.tipoEntidad === "COMPROMISO_BECARIO") {
    return {
      titulo: nuevo
        ? `Compromiso ${etiquetaCodigo(nuevo).toLowerCase()}`
        : "Actualización de compromiso",
      transicion,
      icono: nuevo === "APROBADO" ? "activa" : nuevo === "RECHAZADO" ? "alerta" : "compromiso",
    };
  }
  return {
    titulo: nuevo ? `Beca ${etiquetaCodigo(nuevo).toLowerCase()}` : "Cambio de estado",
    transicion,
    icono:
      nuevo === "ACTIVA" || nuevo === "RENOVADA"
        ? "activa"
        : nuevo === "SUSPENDIDA" || nuevo === "REVOCADA"
          ? "alerta"
          : "neutro",
  };
}

function formatearTamanoArchivo(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function MisBecasView() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const becaIdParam = idDeRuta(searchParams.get("becaId"));
  const { esBecario, cargandoSesion } = usePermisosBeca();

  const [becas, setBecas] = useState<BecaResumenDto[]>([]);
  const [becaSeleccionadaId, setBecaSeleccionadaId] = useState<string | null>(null);
  const [detalle, setDetalle] = useState<BecaDto | null>(null);
  const [filtroLista, setFiltroLista] = useState<FiltroListaBecas>("TODAS");

  const [cargandoLista, setCargandoLista] = useState(true);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const [archivoPdf, setArchivoPdf] = useState<File | null>(null);
  const [errorArchivo, setErrorArchivo] = useState<string | null>(null);
  const [validandoArchivo, setValidandoArchivo] = useState(false);
  const [arrastrando, setArrastrando] = useState(false);
  const [subiendo, setSubiendo] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [modalHistorialAbierto, setModalHistorialAbierto] = useState(false);

  const inputArchivoRef = useRef<HTMLInputElement | null>(null);

  const mapaNombres = useMemo(() => {
    const mapa = new Map<string, string>();
    becas.forEach((b) => {
      mapa.set(b.becaId, codigoVisible(b.codigoBeca) || b.nombrePrograma || "tu beca");
      if (b.nombrePrograma) mapa.set(b.programaBecaId, b.nombrePrograma);
    });
    if (detalle) {
      mapa.set(detalle.becaId, codigoVisible(detalle.codigoBeca) || detalle.nombrePrograma || "tu beca");
      if (detalle.nombrePrograma) mapa.set(detalle.programaBecaId, detalle.nombrePrograma);
      if (detalle.compromiso) mapa.set(detalle.compromiso.compromisoId, "compromiso del becario");
    }
    return mapa;
  }, [becas, detalle]);

  const cargarLista = useCallback(
    async (preferidoId?: string | null) => {
      setCargandoLista(true);
      setErrorLista(null);
      try {
        const respuesta = await consultarBecas({ pagina: 1, tamanoPagina: 50 });
        const lista = respuesta.items;
        setBecas(lista);

        if (lista.length === 0) {
          setBecaSeleccionadaId(null);
          setDetalle(null);
          return;
        }

        const candidatoUrl = preferidoId ?? becaIdParam ?? ultimaBeca();
        const existeCandidato = candidatoUrl
          ? lista.find((b) => b.becaId === candidatoUrl)
          : undefined;
        const activa = lista.find((b) => b.estado.toUpperCase() === "ACTIVA");
        const otorgada = lista.find((b) => b.estado.toUpperCase() === "OTORGADA");
        const suspendida = lista.find((b) => b.estado.toUpperCase() === "SUSPENDIDA");
        const seleccionada = existeCandidato ?? activa ?? otorgada ?? suspendida ?? lista[0];
        setBecaSeleccionadaId(seleccionada?.becaId ?? null);
        if (seleccionada) recordarBeca(seleccionada.becaId);
      } catch (err) {
        setBecas([]);
        setBecaSeleccionadaId(null);
        setDetalle(null);
        setErrorLista(err);
      } finally {
        setCargandoLista(false);
      }
    },
    [becaIdParam],
  );

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  // Admitir enlaces antiguos y limpiar solo su identificador tras resolver la selección.
  useEffect(() => {
    if (!becaIdParam || cargandoLista || errorLista) return;
    const url = new URL(window.location.href);
    url.searchParams.delete("becaId");
    router.replace(url.pathname + url.search + url.hash, { scroll: false });
  }, [becaIdParam, cargandoLista, errorLista, router]);

  const cargarDetalle = useCallback(async (becaId: string) => {
    setCargandoDetalle(true);
    setErrorDetalle(null);
    try {
      const data = await obtenerBeca(becaId);
      setDetalle(data);
    } catch (err) {
      setDetalle(null);
      setErrorDetalle(err);
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  useEffect(() => {
    if (!becaSeleccionadaId) {
      return;
    }
    setArchivoPdf(null);
    setErrorArchivo(null);
    setErrorCarga(null);
    void cargarDetalle(becaSeleccionadaId);
  }, [becaSeleccionadaId, cargarDetalle]);

  const becasFiltradas = useMemo(() => {
    if (filtroLista === "ACTIVAS") return becas.filter((b) => esBecaVigente(b.estado));
    if (filtroLista === "HISTORICAS") return becas.filter((b) => !esBecaVigente(b.estado));
    return becas;
  }, [becas, filtroLista]);

  function seleccionarBeca(becaId: string) {
    if (becaId === becaSeleccionadaId) return;
    setBecaSeleccionadaId(becaId);
    setMensajeExito(null);
    recordarBeca(becaId);
  }

  async function procesarArchivoSeleccionado(file: File | undefined) {
    setErrorCarga(null);
    if (!file) return;

    setValidandoArchivo(true);
    const error = await validarPdfBeca(file);
    setValidandoArchivo(false);

    if (error) {
      setArchivoPdf(null);
      setErrorArchivo(error);
      if (inputArchivoRef.current) inputArchivoRef.current.value = "";
      return;
    }

    setErrorArchivo(null);
    setArchivoPdf(file);
  }

  function manejarCambioArchivo(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    void procesarArchivoSeleccionado(file);
  }

  function manejarDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault();
    setArrastrando(false);
    const file = event.dataTransfer.files?.[0];
    void procesarArchivoSeleccionado(file);
  }

  async function manejarEnviarCompromiso() {
    if (!detalle || !archivoPdf) return;
    setSubiendo(true);
    setErrorCarga(null);
    setMensajeExito(null);
    try {
      const respuesta = await cargarCompromiso(detalle.becaId, archivoPdf);
      setArchivoPdf(null);
      setErrorArchivo(null);
      if (inputArchivoRef.current) inputArchivoRef.current.value = "";
      setMensajeExito(
        `Tu compromiso firmado fue enviado correctamente (intento #${respuesta.numeroIntentoCarga}) y quedó en revisión.`,
      );
      await cargarDetalle(detalle.becaId);
      const listaActualizada = await consultarBecas({ pagina: 1, tamanoPagina: 50 });
      setBecas(listaActualizada.items);
    } catch (err) {
      setErrorCarga(err);
    } finally {
      setSubiendo(false);
    }
  }

  const historialOrdenado = useMemo(() => {
    if (!detalle) return [];
    return [...detalle.historial].sort(
      (a, b) => new Date(b.fechaCambio).getTime() - new Date(a.fechaCambio).getTime(),
    );
  }, [detalle]);

  const historialReciente = useMemo(
    () => historialOrdenado.slice(0, 4),
    [historialOrdenado],
  );

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombres) : null),
    [errorLista, mapaNombres],
  );
  const errorDetalleHumanizado = useMemo(
    () => (errorDetalle ? humanizarErrorServidor(errorDetalle, mapaNombres) : null),
    [errorDetalle, mapaNombres],
  );
  const errorCargaHumanizado = useMemo(
    () => (errorCarga ? humanizarErrorServidor(errorCarga, mapaNombres) : null),
    [errorCarga, mapaNombres],
  );

  const porcentajeAvance = useMemo(() => {
    if (!detalle || detalle.duracionTotalPeriodos <= 0) return 0;
    return Math.min(
      100,
      Math.max(0, (detalle.periodosCursados / detalle.duracionTotalPeriodos) * 100),
    );
  }, [detalle]);

  const puedeSubirCompromiso = useMemo(() => {
    if (!detalle || !esBecario) return false;
    if (!esBecaActiva(detalle.estado)) {
      return false;
    }
    if (!detalle.compromiso) return false;
    const estadoComp = detalle.compromiso.estado;
    return estadoComp === "PENDIENTE_CARGA" || estadoComp === "RECHAZADO";
  }, [detalle, esBecario]);

  const mostrarSeccionCompromiso = Boolean(
    detalle &&
      detalle.estado.toUpperCase() !== "OTORGADA" &&
      !(detalle.estado.toUpperCase() === "REVOCADA" && detalle.fechaActivacion === null) &&
      (detalle.requiereCompromisoFirmado || detalle.compromiso !== null),
  );

  const estadoDesembolsos = detalle ? resumenEstadoDesembolsos(detalle) : null;

  return (
    <div className="space-y-6">
      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Becas
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            {becas.length > 1
              ? "Selecciona una de tus becas para consultar su avance, gestionar compromisos y revisar sus condiciones."
              : "Consulta el avance de tu beca, gestiona tu compromiso firmado y revisa sus condiciones vigentes."}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {becas.length > 0 && (
            <Link
              href="/mis-becas/consentimientos"
              className="inline-flex h-8 items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
            >
              <ShieldCheck className="h-3.5 w-3.5" />
              Mis consentimientos
            </Link>
          )}
          {becas.length > 0 && (
            <span className="inline-flex h-8 items-center rounded-full border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] tabular-nums">
              {becas.length} {becas.length === 1 ? "beca registrada" : "becas registradas"}
            </span>
          )}
          <button
            type="button"
            onClick={() => void cargarLista(becaSeleccionadaId)}
            disabled={cargandoLista || cargandoDetalle}
            className="inline-flex h-8 items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 ${cargandoLista || cargandoDetalle ? "animate-spin" : ""}`}
            />
            Actualizar
          </button>
        </div>
      </section>

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setErrorLista(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {cargandoLista ? (
        <div className="space-y-4">
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-56 w-full rounded-2xl" />
          <Skeleton className="h-44 w-full rounded-2xl" />
        </div>
      ) : becas.length === 0 && !errorLista ? (
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <EmptyState
            icon={<GraduationCap className="h-5 w-5" />}
            title="Aún no tienes becas registradas"
            description="Cuando aceptes una oferta oficial de beca, aparecerá aquí con su avance, compromiso firmado y condiciones."
          />
          <div className="mt-4 flex justify-center">
            <Link href="/mis-ofertas" className={CLASE_BOTON_SECUNDARIO}>
              Revisar mis ofertas
            </Link>
          </div>
        </div>
      ) : (
        <div className="space-y-5">
          {/* Selector adaptativo: oculto con 1 beca, tarjetas con 2-3, pills+select con 4+ */}
          {becas.length >= 2 && becas.length <= 3 && (
            <section className="space-y-2.5" aria-label="Selector de becas">
              <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                Tus becas ({becas.length})
              </p>
              <div className="grid gap-3 md:grid-cols-2 lg:grid-cols-3">
                {becas.map((item) => {
                  const activa = item.becaId === becaSeleccionadaId;
                  const pendienteCompromiso = requiereCargaCompromiso(item);
                  return (
                    <button
                      key={item.becaId}
                      type="button"
                      onClick={() => seleccionarBeca(item.becaId)}
                      aria-pressed={activa}
                      className={`group flex w-full flex-col rounded-xl border p-4 text-left transition-all ${
                        activa
                          ? "border-[#F97316] bg-[#FFF7ED]/70 ring-1 ring-[#F97316]/30"
                          : "border-[#E2E8F0] bg-white hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
                      }`}
                    >
                      <div className="flex w-full items-center justify-between gap-2">
                        <span
                          className={`text-xs font-bold ${
                            activa ? "text-[#EA580C]" : "text-[#475569]"
                          }`}
                        >
                          {codigoVisible(item.codigoBeca) || `Otorgada el ${formatearFecha(item.fechaOtorgamiento)}`}
                        </span>
                        <div className="flex items-center gap-1.5">
                          {pendienteCompromiso && (
                            <span
                              className="h-2 w-2 rounded-full bg-[#F59E0B]"
                              title="Compromiso pendiente de carga"
                            />
                          )}
                          <Badge variant={varianteEstado(item.estado)}>
                            {etiquetaCodigo(item.estado)}
                          </Badge>
                        </div>
                      </div>
                      <p className="mt-1.5 truncate font-display text-sm font-semibold text-[#0F172A]">
                        {item.nombrePrograma ?? "Programa de beca"}
                      </p>
                      <p className="mt-1 text-xs text-[#64748B] tabular-nums">
                        {item.periodosCursados}/{item.duracionTotalPeriodos} periodos cursados
                      </p>
                    </button>
                  );
                })}
              </div>
            </section>
          )}

          {becas.length >= 4 && (
            <section
              className="flex flex-col gap-3 rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs lg:flex-row lg:items-center lg:justify-between"
              aria-label="Selector compacto de becas"
            >
              <div className="flex flex-wrap items-center gap-1.5">
                {(
                  [
                    { id: "TODAS", label: "Todas", count: becas.length },
                    {
                      id: "ACTIVAS",
                      label: "Vigentes",
                      count: becas.filter((b) => esBecaVigente(b.estado)).length,
                    },
                    {
                      id: "HISTORICAS",
                      label: "Históricas",
                      count: becas.filter((b) => !esBecaVigente(b.estado)).length,
                    },
                  ] as const
                ).map((tab) => {
                  const activo = filtroLista === tab.id;
                  return (
                    <button
                      key={tab.id}
                      type="button"
                      onClick={() => {
                        setFiltroLista(tab.id);
                        const siguiente =
                          tab.id === "ACTIVAS"
                            ? becas.filter((b) => esBecaVigente(b.estado))
                            : tab.id === "HISTORICAS"
                              ? becas.filter((b) => !esBecaVigente(b.estado))
                              : becas;
                        const primero = siguiente[0];
                        if (
                          primero &&
                          !siguiente.some((b) => b.becaId === becaSeleccionadaId)
                        ) {
                          seleccionarBeca(primero.becaId);
                        }
                      }}
                      className={`inline-flex items-center gap-1.5 rounded-full border px-3 py-1 text-xs font-semibold transition-colors ${
                        activo
                          ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                          : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                      }`}
                    >
                      <span>{tab.label}</span>
                      <span className="tabular-nums text-[10px] opacity-80">{tab.count}</span>
                    </button>
                  );
                })}
              </div>

              <div className="flex flex-1 items-center gap-2 lg:max-w-md">
                <label htmlFor="selector-beca-activa" className="sr-only">
                  Seleccionar beca
                </label>
                <select
                  id="selector-beca-activa"
                  value={becaSeleccionadaId ?? ""}
                  onChange={(event) => seleccionarBeca(event.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
                >
                  {becasFiltradas.map((item) => (
                    <option key={item.becaId} value={item.becaId}>
                      {codigoVisible(item.codigoBeca) || `Otorgada el ${formatearFecha(item.fechaOtorgamiento)}`} · {item.nombrePrograma ?? "Programa de beca"} —{" "}
                      {etiquetaCodigo(item.estado)} ({item.periodosCursados}/
                      {item.duracionTotalPeriodos} periodos)
                    </option>
                  ))}
                </select>
              </div>
            </section>
          )}

          {Boolean(errorDetalleHumanizado) && (
            <ProblemAlert
              error={errorDetalleHumanizado}
              onDismiss={() => setErrorDetalle(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {cargandoDetalle ? (
            <div className="space-y-4">
              <Skeleton className="h-56 w-full rounded-2xl" />
              <Skeleton className="h-44 w-full rounded-2xl" />
            </div>
          ) : (
            detalle && (
              <div className="space-y-5">
                {ESTADOS_SOLO_LECTURA.has(detalle.estado.toUpperCase()) && (
                  <div className="flex items-start gap-2.5 rounded-xl border border-[#CBD5E1] bg-[#F8FAFC] px-4 py-3 text-xs text-[#334155]">
                    <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#475569]" />
                    <p className="leading-relaxed">
                      Esta beca se encuentra en estado{" "}
                      <strong className="font-semibold text-[#0F172A]">
                        {etiquetaCodigo(detalle.estado)}
                      </strong>{" "}
                      y se muestra en modo solo lectura. No admite nuevas cargas de compromiso.
                    </p>
                  </div>
                )}

                {/* Tarjeta principal */}
                <section className="space-y-5 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
                  <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-start">
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        {codigoVisible(detalle.codigoBeca) && (
                          <span className="text-xs font-bold text-[#EA580C]">
                            {codigoVisible(detalle.codigoBeca)}
                          </span>
                        )}
                        <Badge variant={varianteEstado(detalle.estado)} dot>
                          {etiquetaCodigo(detalle.estado)}
                        </Badge>
                      </div>
                      <h2 className="mt-1.5 font-display text-xl font-bold text-[#0F172A] sm:text-2xl">
                        {detalle.nombrePrograma ?? "Programa de beca"}
                      </h2>
                      <p className="mt-1 text-xs text-[#64748B]">
                        Otorgada el {formatearFecha(detalle.fechaOtorgamiento)}
                        {detalle.fechaActivacion
                          ? ` · Activada el ${formatearFecha(detalle.fechaActivacion)}`
                          : ""}
                        {detalle.fechaConclusionORevocacion
                          ? ` · Cerrada el ${formatearFecha(detalle.fechaConclusionORevocacion)}`
                          : ""}
                      </p>
                    </div>
                  </div>

                  <div className="space-y-2">
                    <div className="flex items-center justify-between gap-2 text-xs">
                      <span className="font-semibold text-[#334155]">
                        Avance de cobertura: {detalle.periodosCursados} de{" "}
                        {detalle.duracionTotalPeriodos}{" "}
                        {detalle.duracionTotalPeriodos === 1
                          ? "periodo cursado"
                          : "periodos cursados"}
                      </span>
                      <span className="font-bold text-[#EA580C] tabular-nums">
                        {porcentajeAvance.toFixed(1)}%
                      </span>
                    </div>
                    <div
                      className="h-2.5 w-full overflow-hidden rounded-full bg-[#F1F5F9]"
                      role="progressbar"
                      aria-valuenow={Math.round(porcentajeAvance)}
                      aria-valuemin={0}
                      aria-valuemax={100}
                    >
                      <div
                        className="h-full rounded-full bg-[#F97316] transition-all duration-300"
                        style={{ width: `${porcentajeAvance}%` }}
                      />
                    </div>
                  </div>

                  <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                    <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                      <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                        Cobertura
                      </p>
                      <p className="mt-1 text-base font-bold text-[#0F172A]">
                        {detalle.coberturaAplicada.modalidad === "MONTO_FIJO" ||
                        detalle.coberturaAplicada.porcentajeCobertura <= 0
                          ? etiquetaCodigo(detalle.coberturaAplicada.modalidad)
                          : `${detalle.coberturaAplicada.porcentajeCobertura}% ${etiquetaCodigo(detalle.coberturaAplicada.modalidad)}`}
                      </p>
                    </div>
                    <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                      <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                        Monto del periodo
                      </p>
                      <p className="mt-1 text-base font-bold text-[#0F172A] tabular-nums">
                        {formatearMonedaUsd(detalle.montoComprometidoPeriodoActual)}
                      </p>
                    </div>
                    <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                      <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                        Desembolsado
                      </p>
                      <p className="mt-1 text-base font-bold text-[#0F172A] tabular-nums">
                        {formatearMonedaUsd(detalle.montoDesembolsadoPeriodoActual)}
                      </p>
                    </div>
                    <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                      <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                        Estado de desembolsos
                      </p>
                      <p className={`mt-1 text-sm font-bold ${estadoDesembolsos?.clase ?? ""}`}>
                        {estadoDesembolsos?.texto}
                      </p>
                    </div>
                  </div>
                </section>

                {/* Oferta pendiente de respuesta (estado OTORGADA) */}
                {detalle.estado.toUpperCase() === "OTORGADA" && (
                  <section className="flex flex-col justify-between gap-4 rounded-2xl border border-[#BFDBFE] bg-[#EFF6FF]/70 p-5 shadow-xs sm:flex-row sm:items-center sm:p-6">
                    <div className="flex items-start gap-3">
                      <Info className="mt-0.5 h-5 w-5 shrink-0 text-[#2563EB]" />
                      <div>
                        <h3 className="font-display text-base font-bold text-[#0F172A]">
                          Oferta pendiente de respuesta
                        </h3>
                        <p className="mt-1 text-xs leading-relaxed text-[#1E3A8A]">
                          Esta beca aún no está activa. Acepta la oferta oficial en Mis Ofertas
                          para activarla y habilitar la gestión del compromiso del becario.
                        </p>
                      </div>
                    </div>
                    <Link
                      href="/mis-ofertas"
                      className={`${CLASE_BOTON_PRIMARIO} h-9 shrink-0 px-4 text-xs`}
                    >
                      Ir a Mis Ofertas
                      <ArrowRight className="h-3.5 w-3.5" />
                    </Link>
                  </section>
                )}

                {detalle.estado.toUpperCase() === "SUSPENDIDA" && detalle.suspensionVigente && (
                  <section className="space-y-3 rounded-2xl border border-[#FDE68A] bg-[#FFFBEB] p-5 text-sm text-[#78350F] shadow-xs sm:p-6">
                    <h3 className="font-display text-base font-bold text-[#0F172A]">
                      Desembolsos suspendidos desde el {formatearFecha(detalle.suspensionVigente.fechaInicio)}
                    </h3>
                    <dl className="space-y-3">
                      <div>
                        <dt className="font-semibold">Motivo de la suspensión</dt>
                        <dd className="whitespace-pre-wrap [overflow-wrap:anywhere]">
                          {textoVisible(detalle.suspensionVigente.motivoSuspension, "—")}
                        </dd>
                      </div>
                      <div>
                        <dt className="font-semibold">Requisitos para reanudar los desembolsos</dt>
                        <dd className="whitespace-pre-wrap [overflow-wrap:anywhere]">
                          {textoVisible(detalle.suspensionVigente.requisitosParaReanudar, "—")}
                        </dd>
                      </div>
                    </dl>
                    {detalle.suspensionVigente.esIndefinida ? (
                      <p>Suspensión indefinida, sin fecha de revisión programada.</p>
                    ) : detalle.suspensionVigente.fechaRevisionProgramada ? (
                      <p>Revisión prevista para el {formatearFecha(detalle.suspensionVigente.fechaRevisionProgramada)}.</p>
                    ) : null}
                  </section>
                )}

                {/* Compromiso del Becario */}
                {mostrarSeccionCompromiso && (
                  <section
                    className={`space-y-4 rounded-2xl border p-5 shadow-xs sm:p-6 ${
                      detalle.compromiso?.estado === "APROBADO"
                        ? "border-[#BBF7D0] bg-[#F0FDF4]/60"
                        : detalle.compromiso?.estado === "RECHAZADO"
                          ? "border-[#FECACA] bg-[#FEF2F2]/60"
                          : "border-[#FDE68A] bg-[#FFFBEB]/60"
                    }`}
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <FileCheck2 className="h-5 w-5 text-[#B45309]" />
                        <h3 className="font-display text-base font-bold text-[#0F172A]">
                          Compromiso del Becario
                          {!detalle.compromisoFirmadoAprobado && (
                            <span className="ml-1.5 text-sm font-normal text-[#475569]">
                              (requisito para activar desembolsos)
                            </span>
                          )}
                        </h3>
                      </div>
                      <Badge
                        variant={varianteEstado(
                          detalle.compromiso?.estado ?? "PENDIENTE_CARGA",
                        )}
                      >
                        {etiquetaCodigo(detalle.compromiso?.estado ?? "PENDIENTE_CARGA")}
                      </Badge>
                    </div>

                    {detalle.compromiso?.estado === "APROBADO" && (
                      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-white px-4 py-3 text-xs text-[#166534]">
                        <div className="flex items-start gap-2">
                          <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                          <div>
                            <p className="font-semibold">Compromiso firmado aprobado</p>
                            {detalle.compromiso.fechaRevision && (
                              <p className="mt-0.5 text-[#15803D]">
                                Validado el {formatearFechaHora(detalle.compromiso.fechaRevision)}.
                              </p>
                            )}
                          </div>
                        </div>
                        {detalle.compromiso.urlPdfFirmado && (
                          <a
                            href={detalle.compromiso.urlPdfFirmado}
                            target="_blank"
                            rel="noopener noreferrer"
                            className={CLASE_BOTON_SECUNDARIO}
                          >
                            <Download className="h-3.5 w-3.5" />
                            Ver PDF firmado
                          </a>
                        )}
                      </div>
                    )}

                    {detalle.compromiso?.estado === "EN_REVISION" && (
                      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#BFDBFE] bg-white px-4 py-3 text-xs text-[#1E3A8A]">
                        <div className="flex items-start gap-2">
                          <Clock className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
                          <div>
                            <p className="font-semibold">
                              Tu compromiso está siendo revisado por coordinación
                            </p>
                            {detalle.compromiso.fechaCargaFirma && (
                              <p className="mt-0.5 text-[#1D4ED8]">
                                Enviado el {formatearFechaHora(detalle.compromiso.fechaCargaFirma)}{" "}
                                (intento #{detalle.compromiso.numeroIntentoCarga}).
                              </p>
                            )}
                          </div>
                        </div>
                        {detalle.compromiso.urlPdfFirmado && (
                          <a
                            href={detalle.compromiso.urlPdfFirmado}
                            target="_blank"
                            rel="noopener noreferrer"
                            className={CLASE_BOTON_SECUNDARIO}
                          >
                            <Download className="h-3.5 w-3.5" />
                            Ver PDF enviado
                          </a>
                        )}
                      </div>
                    )}

                    {detalle.compromiso?.estado === "RECHAZADO" && (
                      <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-white px-4 py-3 text-xs text-[#991B1B]">
                        <AlertCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                        <div>
                          <p className="font-semibold">
                            Tu documento anterior fue observado y debes enviarlo nuevamente
                          </p>
                          {detalle.compromiso.observacionesRevision && (
                            <p className="mt-1 leading-relaxed text-[#7F1D1D]">
                              Observaciones:{" "}
                              {textoVisibleBeca(detalle.compromiso.observacionesRevision)}
                            </p>
                          )}
                        </div>
                      </div>
                    )}

                    {detalle.requiereCompromisoFirmado && detalle.compromiso === null && (
                      <div className="flex items-start gap-2.5 rounded-xl border border-[#E2E8F0] bg-white px-4 py-3 text-xs text-[#475569]">
                        <Clock className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
                        <p className="leading-relaxed">
                          El compromiso aún no ha sido inicializado por el sistema. Si acabas de
                          aceptar tu oferta, intenta actualizar en unos momentos.
                        </p>
                      </div>
                    )}

                    {puedeSubirCompromiso && (
                      <div className="space-y-4">
                        <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                          <div className="flex items-center gap-3 text-xs text-[#334155]">
                            <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[#FED7AA] font-bold text-[#C2410C]">
                              1
                            </span>
                            <span>Descarga la plantilla oficial, fírmala y guárdala en PDF.</span>
                          </div>
                          {detalle.compromiso?.urlPlantillaGenerada ? (
                            <a
                              href={detalle.compromiso.urlPlantillaGenerada}
                              target="_blank"
                              rel="noopener noreferrer"
                              className={CLASE_BOTON_SECUNDARIO}
                            >
                              <Download className="h-3.5 w-3.5" />
                              Descargar plantilla de compromiso (PDF)
                            </a>
                          ) : (
                            <Link href="/consultas" className="text-xs font-semibold text-[#EA580C] hover:underline">
                              ¿No ves la plantilla? Escríbenos en Consultas
                            </Link>
                          )}
                        </div>

                        <div className="space-y-2.5">
                          <div className="flex items-center gap-3 text-xs text-[#334155]">
                            <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[#FED7AA] font-bold text-[#C2410C]">
                              2
                            </span>
                            <span>
                              Adjunta el documento firmado y envíalo para habilitar tus desembolsos.
                            </span>
                          </div>

                          <div className="flex flex-col gap-3 sm:flex-row sm:items-stretch">
                            <div
                              onDragOver={(event) => {
                                event.preventDefault();
                                setArrastrando(true);
                              }}
                              onDragLeave={() => setArrastrando(false)}
                              onDrop={manejarDrop}
                              onClick={() => inputArchivoRef.current?.click()}
                              role="button"
                              tabIndex={0}
                              onKeyDown={(event) => {
                                if (event.key === "Enter" || event.key === " ") {
                                  event.preventDefault();
                                  inputArchivoRef.current?.click();
                                }
                              }}
                              className={`flex flex-1 cursor-pointer items-center justify-center gap-2 rounded-xl border-2 border-dashed px-4 py-3.5 text-center text-xs transition-colors ${
                                arrastrando
                                  ? "border-[#F97316] bg-[#FFF7ED] text-[#C2410C]"
                                  : errorArchivo
                                    ? "border-[#EF4444] bg-[#FEF2F2] text-[#B91C1C]"
                                    : archivoPdf
                                      ? "border-[#86EFAC] bg-[#F0FDF4] text-[#166534]"
                                      : "border-[#CBD5E1] bg-white text-[#475569] hover:border-[#F97316] hover:bg-[#FFF7ED]/40"
                              }`}
                            >
                              <input
                                ref={inputArchivoRef}
                                type="file"
                                accept=".pdf,application/pdf"
                                onChange={manejarCambioArchivo}
                                className="hidden"
                              />
                              {validandoArchivo ? (
                                <>
                                  <Loader2 className="h-4 w-4 animate-spin" />
                                  <span>Verificando archivo...</span>
                                </>
                              ) : archivoPdf ? (
                                <>
                                  <FileText className="h-4 w-4 shrink-0" />
                                  <span className="truncate font-semibold">{textoVisible(archivoPdf.name, "Documento adjunto")}</span>
                                  <span className="shrink-0 opacity-80">
                                    ({formatearTamanoArchivo(archivoPdf.size)})
                                  </span>
                                </>
                              ) : (
                                <>
                                  <Upload className="h-4 w-4 shrink-0" />
                                  <span>
                                    Arrastra tu compromiso firmado aquí o haz clic para seleccionar
                                    · Solo PDF, máx. 5 MB
                                  </span>
                                </>
                              )}
                            </div>

                            <button
                              type="button"
                              onClick={() => void manejarEnviarCompromiso()}
                              disabled={!archivoPdf || subiendo || validandoArchivo}
                              className={`${CLASE_BOTON_PRIMARIO} h-auto min-h-[44px] shrink-0 px-5`}
                            >
                              {subiendo ? (
                                <Loader2 className="h-4 w-4 animate-spin" />
                              ) : (
                                <Send className="h-4 w-4" />
                              )}
                              Enviar compromiso firmado
                            </button>
                          </div>

                          {errorArchivo && (
                            <p className="text-xs font-medium text-[#DC2626]">{errorArchivo}</p>
                          )}
                          {Boolean(errorCargaHumanizado) && (
                            <ProblemAlert
                              error={errorCargaHumanizado}
                              onDismiss={() => setErrorCarga(null)}
                              ocultarMetadatosTecnicos
                            />
                          )}
                        </div>
                      </div>
                    )}

                    {!cargandoSesion &&
                      !esBecario &&
                      detalle.compromiso !== null &&
                      (detalle.compromiso.estado === "PENDIENTE_CARGA" ||
                        detalle.compromiso.estado === "RECHAZADO") && (
                        <p className="text-xs text-[#64748B]">
                          La carga del compromiso firmado está habilitada únicamente para la cuenta
                          titular con rol de becario.
                        </p>
                      )}
                  </section>
                )}

                {/* Grid inferior: Condiciones + Historial */}
                <div className="grid gap-5 lg:grid-cols-2">
                  <section className="flex flex-col justify-between space-y-4 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
                    <div className="space-y-3">
                      <div className="flex items-center justify-between gap-2">
                        <h3 className="font-display text-base font-bold text-[#0F172A]">
                          Condiciones de permanencia congeladas
                        </h3>
                        <span className="inline-flex items-center gap-1 rounded-full border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-0.5 text-[11px] font-semibold text-[#475569]">
                          <Lock className="h-3 w-3" />
                          Vigentes
                        </span>
                      </div>

                      {detalle.oferta?.condicionesSnapshot ? (
                        <div className="space-y-2">
                          <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#334155]">
                            <GraduationCap className="h-4 w-4 shrink-0 text-[#EA580C]" />
                            <span>
                              Promedio mínimo{" "}
                              <strong className="font-semibold text-[#0F172A]">
                                {detalle.oferta.condicionesSnapshot.promedioMinimoRenovacion.toFixed(
                                  2,
                                )}{" "}
                                / 20
                              </strong>
                            </span>
                          </div>
                          <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#334155]">
                            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
                            <span>
                              <strong className="font-semibold text-[#0F172A]">
                                {detalle.oferta.condicionesSnapshot.materiasMinimasAprobadas}{" "}
                                materias aprobadas
                              </strong>{" "}
                              por periodo
                            </span>
                          </div>
                          <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#334155]">
                            <SlidersHorizontal className="h-4 w-4 shrink-0 text-[#D97706]" />
                            <span>
                              Máx.{" "}
                              <strong className="font-semibold text-[#0F172A]">
                                {detalle.oferta.condicionesSnapshot.maximoMateriasReprobadas}{" "}
                                {detalle.oferta.condicionesSnapshot.maximoMateriasReprobadas === 1
                                  ? "reprobada"
                                  : "reprobadas"}
                              </strong>
                            </span>
                          </div>
                          <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#334155]">
                            <HeartHandshake className="h-4 w-4 shrink-0 text-[#2563EB]" />
                            <span>
                              <strong className="font-semibold text-[#0F172A]">
                                {detalle.oferta.condicionesSnapshot.horasServicioPorPeriodo} h
                              </strong>{" "}
                              de servicio comunitario por periodo
                            </span>
                          </div>
                        </div>
                      ) : (
                        <p className="text-xs text-[#64748B]">
                          Esta beca no tiene condiciones detalladas asociadas en su oferta de origen.
                        </p>
                      )}
                    </div>

                    {detalle.oferta?.urlCartaPdf && (
                      <div className="pt-2">
                        <a
                          href={enlaceCartaOferta(detalle.oferta.urlCartaPdf)}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
                        >
                          <Download className="h-3.5 w-3.5" />
                          Descargar carta de oferta (PDF)
                        </a>
                      </div>
                    )}
                  </section>

                  <section className="flex flex-col justify-between space-y-4 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
                    <div className="space-y-3">
                      <h3 className="font-display text-base font-bold text-[#0F172A]">
                        Historial reciente de mi beca
                      </h3>

                      {historialReciente.length === 0 ? (
                        <p className="text-xs text-[#64748B]">
                          Aún no hay eventos registrados en el historial de esta beca.
                        </p>
                      ) : (
                        <ul className="space-y-3">
                          {historialReciente.map((evento) => {
                            const info = resumenEventoHistorial(evento);
                            return (
                              <li key={evento.historialId} className="flex items-start gap-3">
                                <span
                                  className={`mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-full ${
                                    info.icono === "activa"
                                      ? "bg-[#DCFCE7] text-[#15803D]"
                                      : info.icono === "alerta"
                                        ? "bg-[#FEE2E2] text-[#B91C1C]"
                                        : info.icono === "compromiso"
                                          ? "bg-[#FEF3C7] text-[#B45309]"
                                          : "bg-[#DBEAFE] text-[#1D4ED8]"
                                  }`}
                                >
                                  {info.icono === "activa" ? (
                                    <CheckCircle2 className="h-3.5 w-3.5" />
                                  ) : info.icono === "alerta" ? (
                                    <AlertCircle className="h-3.5 w-3.5" />
                                  ) : info.icono === "compromiso" ? (
                                    <FileCheck2 className="h-3.5 w-3.5" />
                                  ) : (
                                    <Clock className="h-3.5 w-3.5" />
                                  )}
                                </span>
                                <div className="min-w-0">
                                  <p className="text-xs font-semibold text-[#0F172A]">
                                    {info.titulo}
                                  </p>
                                  {info.transicion && (
                                    <p className="text-[11px] font-medium text-[#475569]">
                                      {info.transicion}
                                    </p>
                                  )}
                                  {evento.motivo && (
                                    <p className="mt-0.5 text-[11px] text-[#475569]">
                                      {textoVisibleBeca(evento.motivo)}
                                    </p>
                                  )}
                                  <p className="text-[11px] text-[#64748B]">
                                    {formatearFecha(evento.fechaCambio)}
                                  </p>
                                </div>
                              </li>
                            );
                          })}
                        </ul>
                      )}
                    </div>

                    {historialOrdenado.length > 0 && (
                      <div className="flex justify-end border-t border-[#F1F5F9] pt-3">
                        <button
                          type="button"
                          onClick={() => setModalHistorialAbierto(true)}
                          className={CLASE_BOTON_SECUNDARIO}
                        >
                          Ver historial completo
                          <ArrowRight className="h-3.5 w-3.5" />
                        </button>
                      </div>
                    )}
                  </section>
                </div>

                {/* Trámites propios del becario (sin UUIDs) */}
                <MisBecasTramitesPanel key={detalle.becaId} beca={detalle} esBecario={esBecario} />
              </div>
            )
          )}
        </div>
      )}

      {/* Modal historial completo */}
      <Modal
        open={modalHistorialAbierto}
        onClose={() => setModalHistorialAbierto(false)}
        title="Historial completo de mi beca"
        subtitle={
          detalle ? detalle.nombrePrograma ?? "Programa de beca" : undefined
        }
        eyebrow="Trazabilidad"
        maxWidthClass="max-w-xl"
        footer={
          <button
            type="button"
            onClick={() => setModalHistorialAbierto(false)}
            className={CLASE_BOTON_PRIMARIO}
          >
            Cerrar
          </button>
        }
      >
        <ol className="space-y-3">
          {historialOrdenado.map((evento) => {
            const info = resumenEventoHistorial(evento);
            return (
              <li
                key={evento.historialId}
                className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs"
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-semibold text-[#0F172A]">{info.titulo}</span>
                    {info.transicion && (
                      <span className="rounded bg-[#E2E8F0]/70 px-1.5 py-0.5 text-[10px] font-medium text-[#475569]">
                        {info.transicion}
                      </span>
                    )}
                  </div>
                  <span className="text-[11px] text-[#64748B]">
                    {formatearFechaHora(evento.fechaCambio)}
                  </span>
                </div>
                {evento.motivo && (
                  <p className="mt-1.5 leading-relaxed text-[#475569]">
                    {textoVisibleBeca(evento.motivo)}
                  </p>
                )}
                {evento.justificacionDetallada && (
                  <p className="mt-1 leading-relaxed text-[#64748B]">
                    {textoVisibleBeca(evento.justificacionDetallada)}
                  </p>
                )}
              </li>
            );
          })}
        </ol>
      </Modal>
    </div>
  );
}
