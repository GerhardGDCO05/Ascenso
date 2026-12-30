"use client";

import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { idDeRuta } from "@/lib/referencia-ruta";
import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import {
  AlertCircle,
  Ban,
  Check,
  CheckCircle2,
  Clock,
  Download,
  Eye,
  FileCheck2,
  FileText,
  GraduationCap,
  Info,
  Loader2,
  PauseCircle,
  PlayCircle,
  RefreshCw,
  Search,
  ShieldAlert,
  ShieldCheck,
} from "lucide-react";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  consultarBecas,
  obtenerBeca,
  reanudarBeca,
  revisarCompromiso,
  revocarBeca,
  suspenderBeca,
} from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { textoVisibleBeca } from "@/lib/api/ms-becas/http";
import type {
  BecaDto,
  BecaResumenDto,
  HistorialEstadoBecaDto,
  PaginaBecasDto,
} from "@/lib/api/ms-becas/types";
import {
  calcularHuellaRevocacionBeca,
  solicitarAutorizacionOtp,
} from "@/lib/api/ms-plt/otp.service";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const TAMANO_PAGINA = 10;
const MIN_TEXTO_JUSTIFICACION = 10;
const MAX_OBSERVACIONES_COMPROMISO = 1000;

const TABS_ESTADO_BECA: ReadonlyArray<{ value: string; label: string }> = [
  { value: "", label: "Todas" },
  { value: "OTORGADA", label: "Otorgadas" },
  { value: "ACTIVA", label: "Activas" },
  { value: "SUSPENDIDA", label: "Suspendidas" },
  { value: "RENOVADA", label: "Renovadas" },
  { value: "CONCLUIDA", label: "Concluidas" },
  { value: "REVOCADA", label: "Revocadas" },
];

const OPCIONES_COMPROMISO: ReadonlyArray<{ value: string; label: string }> = [
  { value: "", label: "Todos los compromisos" },
  { value: "PENDIENTE_CARGA", label: "Pendiente de carga" },
  { value: "EN_REVISION", label: "En revisión" },
  { value: "APROBADO", label: "Aprobado" },
  { value: "RECHAZADO", label: "Rechazado" },
];

type ModalAccion =
  | "aprobar-compromiso"
  | "observar-compromiso"
  | "suspender"
  | "reanudar"
  | "revocar"
  | null;

function fechaHoyLocalIso(): string {
  const ahora = new Date();
  const y = ahora.getFullYear();
  const m = String(ahora.getMonth() + 1).padStart(2, "0");
  const d = String(ahora.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

const ESTADOS_BECA_TERMINALES = new Set(["CONCLUIDA", "REVOCADA", "RENOVADA"]);

function resumenEventoHistorial(evento: HistorialEstadoBecaDto): {
  titulo: string;
  transicion?: string;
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
    };
  }
  if (evento.tipoEntidad === "COMPROMISO_BECARIO") {
    return {
      titulo: nuevo
        ? `Compromiso ${etiquetaCodigo(nuevo).toLowerCase()}`
        : "Actualización de compromiso",
      transicion,
    };
  }
  return {
    titulo: nuevo ? `Beca ${etiquetaCodigo(nuevo).toLowerCase()}` : "Cambio de estado",
    transicion,
  };
}

function etiquetaDesembolso(beca: BecaDto): { texto: string; clase: string } {
  const estado = beca.estado.toUpperCase();
  if (estado === "OTORGADA") {
    return { texto: "Pendiente de aceptación", clase: "text-[#1D4ED8]" };
  }
  if (estado === "SUSPENDIDA") {
    return { texto: "Suspendida", clase: "text-[#B45309]" };
  }
  if (ESTADOS_BECA_TERMINALES.has(estado)) {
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

export function OtorgadasView() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const becaIdParam = idDeRuta(searchParams.get("becaId"));
  const { esAdminBeca, esUsuarioExternoPortal, puedeAccederPanelBecas, cargandoSesion } =
    usePermisosBeca();

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      const search = typeof window !== "undefined" ? window.location.search : "";
      router.replace(`/mis-becas${search}`);
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const [busquedaInput, setBusquedaInput] = useState("");
  const [busquedaAplicada, setBusquedaAplicada] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState("");
  const [compromisoFiltro, setCompromisoFiltro] = useState("");
  const [pagina, setPagina] = useState(1);

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [errorCatalogos, setErrorCatalogos] = useState<string | null>(null);

  const [datos, setDatos] = useState<PaginaBecasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [drawerAbierto, setDrawerAbierto] = useState(false);
  const [becaResumenDrawer, setBecaResumenDrawer] = useState<BecaResumenDto | null>(null);
  const [becaDetalle, setBecaDetalle] = useState<BecaDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const [modalAccion, setModalAccion] = useState<ModalAccion>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Compromiso
  const [observaciones, setObservaciones] = useState("");
  const [observacionesTocadas, setObservacionesTocadas] = useState(false);

  // Suspensión
  const [motivoSusp, setMotivoSusp] = useState("");
  const [motivoSuspTocado, setMotivoSuspTocado] = useState(false);
  const [requisitosReanudar, setRequisitosReanudar] = useState("");
  const [requisitosTocados, setRequisitosTocados] = useState(false);
  const [fechaInicio, setFechaInicio] = useState("");
  const [fechaInicioTocada, setFechaInicioTocada] = useState(false);
  const [esIndefinida, setEsIndefinida] = useState(false);
  const [fechaRevision, setFechaRevision] = useState("");
  const [fechaRevisionTocada, setFechaRevisionTocada] = useState(false);
  const [justificacionSusp, setJustificacionSusp] = useState("");
  const [justificacionSuspTocada, setJustificacionSuspTocada] = useState(false);

  // Reanudación
  const [justificacionReanudar, setJustificacionReanudar] = useState("");
  const [justificacionReanudarTocada, setJustificacionReanudarTocada] = useState(false);

  // Revocación definitiva con verificación en dos pasos
  const [justificacionRevocar, setJustificacionRevocar] = useState("");
  const [justificacionRevocarTocada, setJustificacionRevocarTocada] = useState(false);
  const [codigoOtp, setCodigoOtp] = useState("");
  const [codigoOtpTocado, setCodigoOtpTocado] = useState(false);
  const [autorizacionOtpId, setAutorizacionOtpId] = useState<string | null>(null);
  const [solicitandoOtp, setSolicitandoOtp] = useState(false);
  const [otpSolicitadoAviso, setOtpSolicitadoAviso] = useState<string | null>(null);

  const hoyIso = useMemo(() => fechaHoyLocalIso(), []);
  const paramAperturaRef = useRef<string | null>(null);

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
      setCargandoLista(false);
      return;
    }
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarBecas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busquedaAplicada || undefined,
        programaBecaId: programaFiltro || undefined,
        periodoAcademicoId: periodoFiltro || undefined,
        estado: estadoFiltro || undefined,
        estadoCompromiso: compromisoFiltro || undefined,
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(err);
    } finally {
      setCargandoLista(false);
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
    compromisoFiltro,
  ]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const becas = useMemo(() => datos?.items ?? [], [datos]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    becas.forEach((b) => {
      if (b.nombrePrograma && !mapa.has(b.programaBecaId)) {
        mapa.set(b.programaBecaId, b.nombrePrograma);
      }
    });
    return mapa;
  }, [programas, becas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    mapaProgramas.forEach((v, k) => mapa.set(k, v));
    mapaPeriodos.forEach((v, k) => mapa.set(k, v));
    becas.forEach((b) => {
      mapa.set(b.becaId, referenciaBeca(b));
    });
    if (becaDetalle) {
      mapa.set(becaDetalle.becaId, referenciaBeca(becaDetalle));
      if (becaDetalle.compromiso) {
        mapa.set(becaDetalle.compromiso.compromisoId, "compromiso del becario");
      }
    }
    return mapa;
  }, [mapaProgramas, mapaPeriodos, becas, becaDetalle]);

  const abrirFicha = useCallback(async (becaId: string, resumen?: BecaResumenDto | null) => {
    setBecaResumenDrawer(resumen ?? null);
    setBecaDetalle(null);
    setErrorDetalle(null);
    setDrawerAbierto(true);
    setCargandoDetalle(true);
    try {
      const data = await obtenerBeca(becaId);
      setBecaDetalle(data);
    } catch (err) {
      setErrorDetalle(err);
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  useEffect(() => {
    if (!becaIdParam || paramAperturaRef.current === becaIdParam) return;
    paramAperturaRef.current = becaIdParam;
    const encontrada = becas.find((b) => b.becaId === becaIdParam) ?? null;
    void abrirFicha(becaIdParam, encontrada);
  }, [becaIdParam, becas, abrirFicha]);

  function abrirModalAccion(accion: ModalAccion) {
    setErrorModal(null);
    setObservaciones("");
    setObservacionesTocadas(false);
    setMotivoSusp("");
    setMotivoSuspTocado(false);
    setRequisitosReanudar("");
    setRequisitosTocados(false);
    setFechaInicio(hoyIso);
    setFechaInicioTocada(false);
    setEsIndefinida(false);
    setFechaRevision("");
    setFechaRevisionTocada(false);
    setJustificacionSusp("");
    setJustificacionSuspTocada(false);
    setJustificacionReanudar("");
    setJustificacionReanudarTocada(false);
    setJustificacionRevocar("");
    setJustificacionRevocarTocada(false);
    setCodigoOtp("");
    setCodigoOtpTocado(false);
    setAutorizacionOtpId(null);
    setOtpSolicitadoAviso(null);
    setModalAccion(accion);
  }

  // Validaciones en vivo
  const errorObservaciones = useMemo(() => {
    const len = observaciones.trim().length;
    if (modalAccion === "observar-compromiso") {
      if (len === 0) {
        return observacionesTocadas
          ? "Debes indicar las observaciones al observar o rechazar el compromiso."
          : null;
      }
      if (len > MAX_OBSERVACIONES_COMPROMISO) {
        return `Las observaciones no pueden superar ${MAX_OBSERVACIONES_COMPROMISO} caracteres.`;
      }
    } else if (modalAccion === "aprobar-compromiso" && len > MAX_OBSERVACIONES_COMPROMISO) {
      return `Las observaciones no pueden superar ${MAX_OBSERVACIONES_COMPROMISO} caracteres.`;
    }
    return null;
  }, [modalAccion, observaciones, observacionesTocadas]);

  const errorMotivoSusp = useMemo(() => {
    if (!motivoSuspTocado) return null;
    const len = motivoSusp.trim().length;
    if (len === 0) return "El motivo de la suspensión es obligatorio.";
    if (len < MIN_TEXTO_JUSTIFICACION) {
      return `Faltan ${MIN_TEXTO_JUSTIFICACION - len} caracteres para completar el mínimo de ${MIN_TEXTO_JUSTIFICACION}.`;
    }
    return null;
  }, [motivoSusp, motivoSuspTocado]);

  const errorRequisitos = useMemo(() => {
    if (!requisitosTocados) return null;
    return requisitosReanudar.trim().length === 0
      ? "Indica los requisitos para reanudar la beca."
      : null;
  }, [requisitosReanudar, requisitosTocados]);

  const errorFechaInicio = useMemo(() => {
    if (!fechaInicioTocada) return null;
    if (!fechaInicio) return "Selecciona la fecha de inicio de la suspensión.";
    if (fechaInicio < hoyIso) return "La fecha de inicio no puede ser anterior a hoy.";
    return null;
  }, [fechaInicio, fechaInicioTocada, hoyIso]);

  const errorFechaRevision = useMemo(() => {
    if (esIndefinida || !fechaRevisionTocada) return null;
    if (!fechaRevision) {
      return "Selecciona una fecha de revisión o marca la suspensión como indefinida.";
    }
    const minRev = fechaInicio || hoyIso;
    if (fechaRevision < minRev) {
      return "La fecha de revisión no puede ser anterior a la fecha de inicio.";
    }
    return null;
  }, [esIndefinida, fechaRevision, fechaRevisionTocada, fechaInicio, hoyIso]);

  const errorJustificacionSusp = useMemo(() => {
    if (!justificacionSuspTocada) return null;
    const len = justificacionSusp.trim().length;
    if (len === 0) return "La justificación es obligatoria.";
    if (len < MIN_TEXTO_JUSTIFICACION) {
      return `Faltan ${MIN_TEXTO_JUSTIFICACION - len} caracteres para completar el mínimo de ${MIN_TEXTO_JUSTIFICACION}.`;
    }
    return null;
  }, [justificacionSusp, justificacionSuspTocada]);

  const errorJustificacionReanudar = useMemo(() => {
    if (!justificacionReanudarTocada) return null;
    const len = justificacionReanudar.trim().length;
    if (len === 0) return "La justificación es obligatoria.";
    if (len < MIN_TEXTO_JUSTIFICACION) {
      return `Faltan ${MIN_TEXTO_JUSTIFICACION - len} caracteres para completar el mínimo de ${MIN_TEXTO_JUSTIFICACION}.`;
    }
    return null;
  }, [justificacionReanudar, justificacionReanudarTocada]);

  const errorJustificacionRevocar = useMemo(() => {
    if (!justificacionRevocarTocada) return null;
    const len = justificacionRevocar.trim().length;
    if (len === 0) return "La justificación es obligatoria.";
    if (len < MIN_TEXTO_JUSTIFICACION) {
      return `Faltan ${MIN_TEXTO_JUSTIFICACION - len} caracteres para completar el mínimo de ${MIN_TEXTO_JUSTIFICACION}.`;
    }
    return null;
  }, [justificacionRevocar, justificacionRevocarTocada]);

  const errorCodigoOtp = useMemo(() => {
    if (!codigoOtpTocado) return null;
    if (codigoOtp.length === 0) return "Ingresa el código de verificación de 6 dígitos.";
    if (codigoOtp.length !== 6) return "El código debe tener exactamente 6 dígitos.";
    return null;
  }, [codigoOtp, codigoOtpTocado]);

  const puedeEnviarModal = useMemo(() => {
    if (procesando) return false;
    if (modalAccion === "aprobar-compromiso") {
      return observaciones.trim().length <= MAX_OBSERVACIONES_COMPROMISO;
    }
    if (modalAccion === "observar-compromiso") {
      const len = observaciones.trim().length;
      return len > 0 && len <= MAX_OBSERVACIONES_COMPROMISO;
    }
    if (modalAccion === "suspender") {
      const okRevision = esIndefinida
        ? true
        : Boolean(fechaRevision) && fechaRevision >= (fechaInicio || hoyIso);
      return (
        motivoSusp.trim().length >= MIN_TEXTO_JUSTIFICACION &&
        requisitosReanudar.trim().length > 0 &&
        Boolean(fechaInicio) &&
        fechaInicio >= hoyIso &&
        okRevision &&
        justificacionSusp.trim().length >= MIN_TEXTO_JUSTIFICACION
      );
    }
    if (modalAccion === "reanudar") {
      return justificacionReanudar.trim().length >= MIN_TEXTO_JUSTIFICACION;
    }
    if (modalAccion === "revocar") {
      return (
        justificacionRevocar.trim().length >= MIN_TEXTO_JUSTIFICACION &&
        Boolean(autorizacionOtpId) &&
        codigoOtp.length === 6
      );
    }
    return false;
  }, [
    procesando,
    modalAccion,
    observaciones,
    esIndefinida,
    fechaRevision,
    fechaInicio,
    hoyIso,
    motivoSusp,
    requisitosReanudar,
    justificacionSusp,
    justificacionReanudar,
    justificacionRevocar,
    autorizacionOtpId,
    codigoOtp,
  ]);

  async function manejarSolicitarCodigoRevocacion() {
    if (!becaDetalle) return;
    setJustificacionRevocarTocada(true);
    const limpia = justificacionRevocar.trim();
    if (limpia.length < MIN_TEXTO_JUSTIFICACION) {
      return;
    }

    setSolicitandoOtp(true);
    setErrorModal(null);
    setOtpSolicitadoAviso(null);
    try {
      const huellaPayload = await calcularHuellaRevocacionBeca(becaDetalle.becaId, limpia);
      const respuesta = await solicitarAutorizacionOtp({
        operacion: "REVOCAR_BECA",
        recursoTipo: "BECA",
        recursoId: becaDetalle.becaId,
        huellaPayload,
      });
      setAutorizacionOtpId(respuesta.autorizacionOtpId);
      setOtpSolicitadoAviso(
        `Código de verificación emitido. Vence el ${formatearFechaHora(respuesta.fechaExpiracionUtc)}.`,
      );
    } catch (err) {
      setAutorizacionOtpId(null);
      setErrorModal(err);
    } finally {
      setSolicitandoOtp(false);
    }
  }

  async function manejarSubmitModal(event: FormEvent) {
    event.preventDefault();
    if (!becaDetalle || !modalAccion) return;

    setErrorModal(null);

    if (modalAccion === "aprobar-compromiso" || modalAccion === "observar-compromiso") {
      setObservacionesTocadas(true);
      const compromiso = becaDetalle.compromiso;
      if (!compromiso) return;
      const aprobar = modalAccion === "aprobar-compromiso";
      const textoObs = observaciones.trim();
      if (!aprobar && !textoObs) return;
      if (textoObs.length > MAX_OBSERVACIONES_COMPROMISO) return;

      setProcesando(true);
      try {
        const res = await revisarCompromiso(compromiso.compromisoId, {
          aprobar,
          observaciones: textoObs || null,
        });
        setModalAccion(null);
        setMensajeExito(
          aprobar
            ? res.habilitadaParaDesembolso
              ? `Compromiso de ${referenciaBeca(becaDetalle)} aprobado correctamente. Los desembolsos quedaron habilitados.`
              : `Compromiso de ${referenciaBeca(becaDetalle)} aprobado correctamente.`
            : `Compromiso de ${referenciaBeca(becaDetalle)} observado. El becario podrá cargar una nueva versión.`,
        );
        await Promise.all([abrirFicha(becaDetalle.becaId, becaResumenDrawer), cargarLista()]);
      } catch (err) {
        setErrorModal(err);
      } finally {
        setProcesando(false);
      }
      return;
    }

    if (modalAccion === "suspender") {
      setMotivoSuspTocado(true);
      setRequisitosTocados(true);
      setFechaInicioTocada(true);
      setFechaRevisionTocada(true);
      setJustificacionSuspTocada(true);
      if (!puedeEnviarModal) return;

      setProcesando(true);
      try {
        await suspenderBeca(becaDetalle.becaId, {
          motivo: motivoSusp.trim(),
          requisitosParaReanudar: requisitosReanudar.trim(),
          fechaInicio,
          fechaRevision: esIndefinida ? null : fechaRevision,
          esIndefinida,
          justificacion: justificacionSusp.trim(),
        });
        setModalAccion(null);
        setMensajeExito(`La beca ${referenciaBeca(becaDetalle)} fue suspendida correctamente.`);
        await Promise.all([abrirFicha(becaDetalle.becaId, becaResumenDrawer), cargarLista()]);
      } catch (err) {
        setErrorModal(err);
      } finally {
        setProcesando(false);
      }
      return;
    }

    if (modalAccion === "reanudar") {
      setJustificacionReanudarTocada(true);
      if (justificacionReanudar.trim().length < MIN_TEXTO_JUSTIFICACION) return;

      setProcesando(true);
      try {
        await reanudarBeca(becaDetalle.becaId, {
          justificacion: justificacionReanudar.trim(),
        });
        setModalAccion(null);
        setMensajeExito(`La beca ${referenciaBeca(becaDetalle)} fue reanudada correctamente.`);
        await Promise.all([abrirFicha(becaDetalle.becaId, becaResumenDrawer), cargarLista()]);
      } catch (err) {
        setErrorModal(err);
      } finally {
        setProcesando(false);
      }
      return;
    }

    if (modalAccion === "revocar") {
      setJustificacionRevocarTocada(true);
      setCodigoOtpTocado(true);
      if (!autorizacionOtpId || codigoOtp.length !== 6) return;
      if (justificacionRevocar.trim().length < MIN_TEXTO_JUSTIFICACION) return;

      setProcesando(true);
      try {
        await revocarBeca(
          becaDetalle.becaId,
          { justificacion: justificacionRevocar.trim(), codigoOtp },
          { autorizacionOtpId },
        );
        setModalAccion(null);
        setMensajeExito(`La beca ${referenciaBeca(becaDetalle)} fue revocada definitivamente.`);
        await Promise.all([abrirFicha(becaDetalle.becaId, becaResumenDrawer), cargarLista()]);
      } catch (err) {
        setErrorModal(err);
      } finally {
        setProcesando(false);
      }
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
  const errorModalHumanizado = useMemo(
    () => (errorModal ? humanizarErrorServidor(errorModal, mapaNombresErrores) : null),
    [errorModal, mapaNombresErrores],
  );

  const historialDrawer = useMemo(() => {
    if (!becaDetalle) return [];
    return [...becaDetalle.historial]
      .sort((a, b) => new Date(b.fechaCambio).getTime() - new Date(a.fechaCambio).getTime())
      .slice(0, 6);
  }, [becaDetalle]);

  const estadoDrawer = becaDetalle?.estado ?? becaResumenDrawer?.estado ?? "";
  const codigoDrawer = referenciaBeca(becaResumenDrawer ?? becaDetalle);
  const programaDrawer =
    becaDetalle?.nombrePrograma ??
    becaResumenDrawer?.nombrePrograma ??
    (becaDetalle
      ? mapaProgramas.get(becaDetalle.programaBecaId)
      : becaResumenDrawer
        ? mapaProgramas.get(becaResumenDrawer.programaBecaId)
        : undefined) ??
    "Programa de beca";
  const periodoDrawer = becaDetalle
    ? mapaPeriodos.get(becaDetalle.periodoVigenteActualId)
    : becaResumenDrawer
      ? mapaPeriodos.get(becaResumenDrawer.periodoVigenteActualId)
      : undefined;
  const documentoDrawer = becaResumenDrawer?.numeroDocumentoEstudiante;
  const estadoDesembolsoDrawer = becaDetalle ? etiquetaDesembolso(becaDetalle) : null;

  const puedeSuspender = Boolean(becaDetalle) && esAdminBeca && becaDetalle?.estado === "ACTIVA";
  const puedeReanudar =
    Boolean(becaDetalle) && esAdminBeca && becaDetalle?.estado === "SUSPENDIDA";
  const puedeRevocar =
    Boolean(becaDetalle) &&
    esAdminBeca &&
    (becaDetalle?.estado === "OTORGADA" ||
      becaDetalle?.estado === "ACTIVA" ||
      becaDetalle?.estado === "SUSPENDIDA");
  const estadoBecaDetalle = becaDetalle?.estado.toUpperCase() ?? "";
  const compromisoDrawer = becaDetalle?.compromiso ?? null;
  const puedeRevisarCompromiso =
    Boolean(becaDetalle) &&
    esAdminBeca &&
    !ESTADOS_BECA_TERMINALES.has(estadoBecaDetalle) &&
    estadoBecaDetalle !== "OTORGADA" &&
    compromisoDrawer?.estado === "EN_REVISION";

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Cartera de Becas Otorgadas
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Supervisa becas vigentes, revisa compromisos firmados y gestiona suspensiones,
            reanudaciones o cierres.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarLista()}
          disabled={cargandoLista}
          className={CLASE_BOTON_SECUNDARIO}
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargandoLista ? "animate-spin" : ""}`} />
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
            Esta sección es de solo lectura para tu cuenta. La revisión de compromisos y las
            acciones de ciclo de vida están restringidas a Coordinación y Dirección.
          </p>
        </div>
      )}

      {errorCatalogos && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
          <span className="inline-flex items-center gap-2">
            <AlertCircle className="h-4 w-4 shrink-0 text-[#D97706]" />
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
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)]">
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="search"
              aria-label="Buscar beca"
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

          <select
            aria-label="Filtrar por estado del compromiso"
            value={compromisoFiltro}
            onChange={(event) => {
              setCompromisoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs text-[#475569] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/15"
          >
            {OPCIONES_COMPROMISO.map((op) => (
              <option key={op.label} value={op.value}>
                {op.label}
              </option>
            ))}
          </select>
        </div>

        <div
          className="flex flex-wrap items-center gap-1.5"
          role="tablist"
          aria-label="Filtrar por estado de la beca"
        >
          {TABS_ESTADO_BECA.map((tab) => {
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
      {becas.length === 0 && Boolean(errorLista) ? null : (
        <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          {cargandoLista ? (
            <div className="space-y-3 p-4">
              <Skeleton className="h-9 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
              <Skeleton className="h-12 w-full" />
            </div>
          ) : becas.length === 0 ? (
            <div className="p-6">
              {!cargandoSesion && !esAdminBeca ? (
                <EmptyState
                  icon={<Info className="h-5 w-5" />}
                  title="Tu cuenta no tiene alcance para consultar la cartera de becas"
                  description="Para revisar becas otorgadas necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
                />
              ) : (
                <EmptyState
                  icon={<GraduationCap className="h-5 w-5" />}
                  title="No se encontraron becas otorgadas"
                  description="Ajusta los filtros de búsqueda, programa, periodo, estado o compromiso para consultar otros registros."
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
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Cobertura y monto</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Compromiso firmado</th>
                    <th className="whitespace-nowrap px-4 py-3 font-bold">Estado de beca</th>
                    <th className="whitespace-nowrap px-4 py-3 text-right font-bold">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                  {becas.map((item) => {
                    const nombrePrograma =
                      item.nombrePrograma ??
                      mapaProgramas.get(item.programaBecaId) ??
                      "Programa de beca";
                    const estadoItem = item.estado.toUpperCase();
                    const compromisoPorRevisar =
                      esAdminBeca &&
                      !ESTADOS_BECA_TERMINALES.has(estadoItem) &&
                      estadoItem !== "OTORGADA" &&
                      item.estadoCompromiso === "EN_REVISION";

                    return (
                      <tr key={item.becaId} className="hover:bg-[#F8FAFC]">
                        <td className="whitespace-nowrap px-4 py-3.5 font-semibold text-[#0F172A]">
                          {item.numeroDocumentoEstudiante}
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="font-mono text-xs font-bold text-[#0F172A]">
                            {codigoVisible(item.codigoBeca) || `Otorgada el ${formatearFecha(item.fechaOtorgamiento)}`}
                          </div>
                          <div className="text-[11px] text-[#64748B]">{nombrePrograma}</div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {item.coberturaModalidad === "MONTO_FIJO" ||
                            item.porcentajeCobertura <= 0
                              ? etiquetaCodigo(item.coberturaModalidad)
                              : `${item.porcentajeCobertura}% ${etiquetaCodigo(item.coberturaModalidad)}`}
                          </div>
                          <div className="text-[11px] text-[#64748B] tabular-nums">
                            {formatearMonedaUsd(item.montoComprometidoPeriodoActual)} / periodo ·{" "}
                            {item.periodosCursados}/{item.duracionTotalPeriodos} periodos
                          </div>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          {estadoItem === "OTORGADA" ? (
                            <Badge variant="info">Pendiente de aceptación</Badge>
                          ) : estadoItem === "REVOCADA" && item.fechaActivacion === null ? (
                            <Badge variant="neutral">No aplica</Badge>
                          ) : !item.requiereCompromisoFirmado ? (
                            <Badge variant="neutral">No requerido</Badge>
                          ) : (
                            <Badge
                              variant={varianteEstado(
                                item.estadoCompromiso ?? "PENDIENTE_CARGA",
                              )}
                            >
                              {etiquetaCodigo(item.estadoCompromiso ?? "PENDIENTE_CARGA")}
                            </Badge>
                          )}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <Badge variant={varianteEstado(item.estado)} dot>
                            {etiquetaCodigo(item.estado)}
                          </Badge>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right">
                          <div className="inline-flex items-center gap-2">
                            {compromisoPorRevisar && (
                              <button
                                type="button"
                                onClick={() => void abrirFicha(item.becaId, item)}
                                className={`${CLASE_BOTON_PRIMARIO} h-8 px-3 text-xs`}
                              >
                                Revisar compromiso
                              </button>
                            )}
                            <button
                              type="button"
                              onClick={() => void abrirFicha(item.becaId, item)}
                              className={CLASE_BOTON_SECUNDARIO}
                            >
                              Ver ficha
                            </button>
                          </div>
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
                etiquetaEntidad="becas"
              />
            )}
          </>
        )}
      </section>
      )}

      {/* Drawer lateral: Ficha de la Beca */}
      <Drawer
        open={drawerAbierto}
        onClose={() => setDrawerAbierto(false)}
        title={programaDrawer}
        subtitle={
          [documentoDrawer ? `Documento ${documentoDrawer}` : null, periodoDrawer]
            .filter(Boolean)
            .join(" · ") || undefined
        }
        eyebrow={codigoDrawer}
        footer={
          becaDetalle?.oferta?.urlCartaPdf ? (
            <div className="flex w-full items-center justify-between gap-2">
              <a
                href={enlaceCartaOferta(becaDetalle.oferta.urlCartaPdf)}
                target="_blank"
                rel="noopener noreferrer"
                className={CLASE_BOTON_SECUNDARIO}
              >
                <Download className="h-3.5 w-3.5" />
                Descargar carta de oferta (PDF)
              </a>
            </div>
          ) : undefined
        }
      >
        <div className="space-y-5">
          {Boolean(errorDetalleHumanizado) && (
            <ProblemAlert
              error={errorDetalleHumanizado}
              onDismiss={() => setErrorDetalle(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {cargandoDetalle && !becaDetalle ? (
            <div className="space-y-3">
              <Skeleton className="h-28 w-full rounded-xl" />
              <Skeleton className="h-32 w-full rounded-xl" />
              <Skeleton className="h-24 w-full rounded-xl" />
            </div>
          ) : (
            becaDetalle && (
              <>
                <div className="flex items-center justify-between gap-2">
                  <span className="text-xs font-semibold text-[#64748B]">Estado de la beca</span>
                  <div className="flex items-center gap-2">
                    {cargandoDetalle && (
                      <Loader2 className="h-3.5 w-3.5 animate-spin text-[#F97316]" />
                    )}
                    <Badge variant={varianteEstado(estadoDrawer)} dot>
                      {etiquetaCodigo(estadoDrawer)}
                    </Badge>
                  </div>
                </div>

                {ESTADOS_BECA_TERMINALES.has(estadoBecaDetalle) && (
                  <div className="flex items-start gap-2 rounded-xl border border-[#CBD5E1] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#334155]">
                    <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#475569]" />
                    <p>
                      Esta beca está en estado{" "}
                      <strong className="text-[#0F172A]">
                        {etiquetaCodigo(becaDetalle.estado)}
                      </strong>{" "}
                      y se encuentra en modo solo lectura.
                    </p>
                  </div>
                )}

                {/* Condiciones congeladas */}
                <section className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                  <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                    Condiciones congeladas de la beca
                  </p>
                  <div className="grid gap-3 sm:grid-cols-2">
                    <div className="sm:col-span-2">
                      <p className="text-[11px] text-[#64748B]">Cobertura asignada</p>
                      <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                        {becaDetalle.coberturaAplicada.modalidad === "MONTO_FIJO" ||
                        becaDetalle.coberturaAplicada.porcentajeCobertura <= 0
                          ? etiquetaCodigo(becaDetalle.coberturaAplicada.modalidad)
                          : `${becaDetalle.coberturaAplicada.porcentajeCobertura}% ${etiquetaCodigo(becaDetalle.coberturaAplicada.modalidad)}`}{" "}
                        · {formatearMonedaUsd(becaDetalle.montoComprometidoPeriodoActual)} / periodo
                      </p>
                    </div>
                    <div>
                      <p className="text-[11px] text-[#64748B]">Desembolsado</p>
                      <p className="mt-0.5 text-xs font-bold text-[#0F172A] tabular-nums">
                        {formatearMonedaUsd(becaDetalle.montoDesembolsadoPeriodoActual)}
                      </p>
                    </div>
                    <div>
                      <p className="text-[11px] text-[#64748B]">Estado de desembolsos</p>
                      <p className={`mt-0.5 text-xs font-bold ${estadoDesembolsoDrawer?.clase ?? ""}`}>
                        {estadoDesembolsoDrawer?.texto}
                      </p>
                    </div>
                    <div>
                      <p className="text-[11px] text-[#64748B]">Periodos cursados</p>
                      <p className="mt-0.5 text-xs font-bold text-[#0F172A] tabular-nums">
                        {becaDetalle.periodosCursados} / {becaDetalle.duracionTotalPeriodos}
                      </p>
                    </div>
                    <div>
                      <p className="text-[11px] text-[#64748B]">Promedio mínimo</p>
                      <p className="mt-0.5 text-xs font-bold text-[#0F172A] tabular-nums">
                        {becaDetalle.oferta?.condicionesSnapshot
                          ? `${becaDetalle.oferta.condicionesSnapshot.promedioMinimoRenovacion.toFixed(2)} / 20`
                          : "—"}
                      </p>
                    </div>
                  </div>
                </section>

                {/* Compromiso del becario */}
                {(becaDetalle.requiereCompromisoFirmado || compromisoDrawer !== null) && (
                  estadoBecaDetalle === "OTORGADA" ? (
                    <section className="space-y-2 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF]/70 p-4">
                      <div className="flex items-center justify-between gap-2">
                        <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#0F172A]">
                          <FileCheck2 className="h-4 w-4 text-[#2563EB]" />
                          Compromiso del becario
                        </span>
                        <Badge variant="info">Pendiente de aceptación</Badge>
                      </div>
                      <p className="text-xs text-[#1E3A8A]">
                        El compromiso se habilitará cuando el postulante acepte la oferta oficial.
                      </p>
                    </section>
                  ) : estadoBecaDetalle === "REVOCADA" && becaDetalle.fechaActivacion === null ? (
                    <section className="space-y-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                      <div className="flex items-center justify-between gap-2">
                        <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#0F172A]">
                          <FileCheck2 className="h-4 w-4 text-[#64748B]" />
                          Compromiso del becario
                        </span>
                        <Badge variant="neutral">No aplica</Badge>
                      </div>
                      <p className="text-xs text-[#475569]">
                        La oferta fue cerrada antes de activarse la beca.
                      </p>
                    </section>
                  ) : (
                  <section
                    className={`space-y-3 rounded-xl border p-4 ${
                      compromisoDrawer?.estado === "EN_REVISION"
                        ? "border-[#FDE68A] bg-[#FFFBEB]"
                        : compromisoDrawer?.estado === "APROBADO"
                          ? "border-[#BBF7D0] bg-[#F0FDF4]"
                          : compromisoDrawer?.estado === "RECHAZADO"
                            ? "border-[#FECACA] bg-[#FEF2F2]"
                            : "border-[#E2E8F0] bg-white"
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#0F172A]">
                        <FileCheck2 className="h-4 w-4 text-[#B45309]" />
                        Compromiso del becario
                      </span>
                      <Badge
                        variant={varianteEstado(compromisoDrawer?.estado ?? "PENDIENTE_CARGA")}
                      >
                        {etiquetaCodigo(compromisoDrawer?.estado ?? "PENDIENTE_CARGA")}
                      </Badge>
                    </div>

                    {compromisoDrawer?.urlPdfFirmado ? (
                      <div className="flex items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2.5">
                        <div className="flex min-w-0 items-center gap-2.5">
                          <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-[#FEE2E2] text-[#DC2626]">
                            <FileText className="h-4 w-4" />
                          </span>
                          <div className="min-w-0">
                            <p className="truncate text-xs font-semibold text-[#0F172A]">
                              Compromiso firmado · intento #{compromisoDrawer.numeroIntentoCarga}
                            </p>
                            {compromisoDrawer.fechaCargaFirma && (
                              <p className="text-[11px] text-[#64748B]">
                                Cargado el {formatearFecha(compromisoDrawer.fechaCargaFirma)}
                              </p>
                            )}
                          </div>
                        </div>
                        <div className="flex shrink-0 items-center gap-1">
                          <a
                            href={compromisoDrawer.urlPdfFirmado}
                            target="_blank"
                            rel="noopener noreferrer"
                            title="Ver PDF"
                            className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                          >
                            <Eye className="h-3.5 w-3.5" />
                          </a>
                          <a
                            href={compromisoDrawer.urlPdfFirmado}
                            download
                            title="Descargar PDF"
                            className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                          >
                            <Download className="h-3.5 w-3.5" />
                          </a>
                        </div>
                      </div>
                    ) : (
                      <p className="text-xs text-[#64748B]">
                        El becario aún no ha cargado el compromiso firmado en PDF.
                      </p>
                    )}

                    {compromisoDrawer?.observacionesRevision && (
                      <p className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs text-[#475569]">
                        <strong className="text-[#0F172A]">Observaciones: </strong>
                        {textoVisibleBeca(compromisoDrawer.observacionesRevision)}
                      </p>
                    )}

                    {puedeRevisarCompromiso && (
                      <div className="grid grid-cols-2 gap-2 pt-1">
                        <button
                          type="button"
                          onClick={() => abrirModalAccion("observar-compromiso")}
                          className={CLASE_BOTON_SECUNDARIO}
                        >
                          Observar
                        </button>
                        <button
                          type="button"
                          onClick={() => abrirModalAccion("aprobar-compromiso")}
                          className={`${CLASE_BOTON_PRIMARIO} h-9 px-3 text-xs`}
                        >
                          <Check className="h-3.5 w-3.5" />
                          Aprobar compromiso
                        </button>
                      </div>
                    )}
                  </section>
                  )
                )}

                {/* Acciones de ciclo de vida */}
                {(puedeSuspender || puedeReanudar || puedeRevocar) && (
                  <section className="space-y-2.5">
                    <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Acciones de ciclo de vida
                    </p>
                    <div className="space-y-2">
                      {puedeSuspender && (
                        <button
                          type="button"
                          onClick={() => abrirModalAccion("suspender")}
                          className={`${CLASE_BOTON_SECUNDARIO} w-full justify-center`}
                        >
                          <PauseCircle className="h-4 w-4" />
                          Suspender beca
                        </button>
                      )}
                      {puedeReanudar && (
                        <button
                          type="button"
                          onClick={() => abrirModalAccion("reanudar")}
                          className={`${CLASE_BOTON_PRIMARIO} w-full justify-center`}
                        >
                          <PlayCircle className="h-4 w-4" />
                          Reanudar beca
                        </button>
                      )}
                      {puedeRevocar && (
                        <>
                          <button
                            type="button"
                            onClick={() => abrirModalAccion("revocar")}
                            className={`${CLASE_BOTON_PELIGRO} w-full justify-center`}
                          >
                            <Ban className="h-4 w-4" />
                            Revocar beca
                          </button>
                          <p className="text-center text-[11px] text-[#64748B]">
                            La revocación definitiva solicita un código de verificación en dos
                            pasos de 6 dígitos.
                          </p>
                        </>
                      )}
                    </div>
                  </section>
                )}

                {/* Historial reciente */}
                <section className="space-y-2.5 border-t border-[#F1F5F9] pt-4">
                  <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                    Historial reciente de cambios
                  </p>
                  {historialDrawer.length === 0 ? (
                    <p className="text-xs text-[#64748B]">Sin eventos registrados aún.</p>
                  ) : (
                    <ul className="space-y-2.5">
                      {historialDrawer.map((ev) => {
                        const info = resumenEventoHistorial(ev);
                        return (
                          <li key={ev.historialId} className="flex items-start gap-2.5 text-xs">
                            <span className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[#F1F5F9] text-[#475569]">
                              {ev.estadoTerminalIrreversible ? (
                                <ShieldAlert className="h-3.5 w-3.5 text-[#DC2626]" />
                              ) : (
                                <Clock className="h-3.5 w-3.5" />
                              )}
                            </span>
                            <div className="min-w-0">
                              <div className="flex flex-wrap items-center gap-1.5">
                                <p className="font-semibold text-[#0F172A]">{info.titulo}</p>
                                {info.transicion && (
                                  <span className="rounded bg-[#F1F5F9] px-1.5 py-0.5 text-[10px] font-medium text-[#475569]">
                                    {info.transicion}
                                  </span>
                                )}
                              </div>
                              <p className="text-[11px] text-[#64748B]">
                                {formatearFechaHora(ev.fechaCambio)}
                              </p>
                              {ev.motivo && (
                                <p className="mt-0.5 text-[11px] text-[#475569]">
                                  {textoVisibleBeca(ev.motivo)}
                                </p>
                              )}
                            </div>
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </section>
              </>
            )
          )}
        </div>
      </Drawer>

      {/* Modales */}
      <Modal
        open={modalAccion !== null}
        onClose={() => {
          if (!procesando && !solicitandoOtp) setModalAccion(null);
        }}
        title={
          modalAccion === "aprobar-compromiso"
            ? "Aprobar compromiso del becario"
            : modalAccion === "observar-compromiso"
              ? "Observar compromiso del becario"
              : modalAccion === "suspender"
                ? "Suspender beca"
                : modalAccion === "reanudar"
                  ? "Reanudar beca"
                  : "Revocar beca definitivamente"
        }
        subtitle={`${codigoDrawer} · ${programaDrawer}`}
        eyebrow={modalAccion === "revocar" ? "Acción irreversible" : "Gestión de beca"}
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorModalHumanizado) && (
              <ProblemAlert
                error={errorModalHumanizado}
                onDismiss={() => setErrorModal(null)}
                ocultarMetadatosTecnicos
              />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setModalAccion(null)}
                disabled={procesando || solicitandoOtp}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-accion-beca-otorgada"
                disabled={!puedeEnviarModal}
                className={
                  modalAccion === "revocar"
                    ? "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#B91C1C] disabled:opacity-60"
                    : CLASE_BOTON_PRIMARIO
                }
              >
                {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
                {modalAccion === "aprobar-compromiso"
                  ? "Confirmar aprobación"
                  : modalAccion === "observar-compromiso"
                    ? "Enviar observación"
                    : modalAccion === "suspender"
                      ? "Confirmar suspensión"
                      : modalAccion === "reanudar"
                        ? "Confirmar reanudación"
                        : "Revocar definitivamente"}
              </button>
            </div>
          </div>
        }
      >
        <form
          id="form-accion-beca-otorgada"
          noValidate
          onSubmit={(event) => void manejarSubmitModal(event)}
          className="space-y-4"
        >
          {(modalAccion === "aprobar-compromiso" || modalAccion === "observar-compromiso") && (
            <>
              <div
                className={`rounded-lg border px-3.5 py-2.5 text-xs ${
                  modalAccion === "aprobar-compromiso"
                    ? "border-[#BBF7D0] bg-[#F0FDF4] text-[#166534]"
                    : "border-[#FDE68A] bg-[#FFFBEB] text-[#92400E]"
                }`}
              >
                {modalAccion === "aprobar-compromiso"
                  ? "Al aprobar el compromiso firmado, los desembolsos de la beca quedarán habilitados."
                  : "Al observar el compromiso, se notificará el motivo y el becario deberá cargar una nueva versión en PDF."}
              </div>

              <div>
                <div className="flex items-center justify-between gap-2">
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="obs-compromiso">
                    Observaciones{" "}
                    {modalAccion === "observar-compromiso" ? (
                      <span className="text-[#EF4444]">*</span>
                    ) : (
                      <span className="font-normal text-[#64748B]">(opcional)</span>
                    )}
                  </label>
                  <span className="text-[11px] text-[#64748B] tabular-nums">
                    {observaciones.length} / {MAX_OBSERVACIONES_COMPROMISO}
                  </span>
                </div>
                <textarea
                  id="obs-compromiso"
                  value={observaciones}
                  onChange={(event) => {
                    setObservaciones(event.target.value);
                    if (!observacionesTocadas) setObservacionesTocadas(true);
                    if (errorModal) setErrorModal(null);
                  }}
                  onBlur={() => setObservacionesTocadas(true)}
                  placeholder={
                    modalAccion === "observar-compromiso"
                      ? "Explica qué debe corregir el becario en el documento."
                      : "Comentario adicional opcional."
                  }
                  aria-invalid={Boolean(errorObservaciones)}
                  className={`${CLASE_AREA_BECA} ${
                    errorObservaciones
                      ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15"
                      : ""
                  }`}
                />
                {errorObservaciones && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorObservaciones}</p>
                )}
              </div>
            </>
          )}

          {modalAccion === "suspender" && (
            <div className="space-y-3.5">
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="susp-motivo">
                  Motivo de la suspensión <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="susp-motivo"
                  value={motivoSusp}
                  maxLength={1000}
                  onChange={(event) => {
                    setMotivoSusp(event.target.value);
                    if (!motivoSuspTocado) setMotivoSuspTocado(true);
                  }}
                  onBlur={() => setMotivoSuspTocado(true)}
                  placeholder="Describe el motivo (mínimo 10 caracteres)."
                  aria-invalid={Boolean(errorMotivoSusp)}
                  className={`${CLASE_AREA_BECA} min-h-[72px] ${
                    errorMotivoSusp ? "border-[#EF4444]" : ""
                  }`}
                />
                {errorMotivoSusp && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorMotivoSusp}</p>
                )}
              </div>

              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="susp-requisitos">
                  Requisitos para reanudar <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="susp-requisitos"
                  type="text"
                  value={requisitosReanudar}
                  maxLength={1000}
                  onChange={(event) => {
                    setRequisitosReanudar(event.target.value);
                    if (!requisitosTocados) setRequisitosTocados(true);
                  }}
                  onBlur={() => setRequisitosTocados(true)}
                  placeholder="Ej. Consignar constancia de matrícula vigente."
                  aria-invalid={Boolean(errorRequisitos)}
                  className={`${CLASE_CAMPO_BECA} ${errorRequisitos ? "border-[#EF4444]" : ""}`}
                />
                {errorRequisitos && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorRequisitos}</p>
                )}
              </div>

              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="susp-inicio">
                    Fecha de inicio <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="susp-inicio"
                    type="date"
                    min={hoyIso}
                    value={fechaInicio}
                    onChange={(event) => {
                      setFechaInicio(event.target.value);
                      setFechaInicioTocada(true);
                    }}
                    onBlur={() => setFechaInicioTocada(true)}
                    aria-invalid={Boolean(errorFechaInicio)}
                    className={`${CLASE_CAMPO_BECA} ${errorFechaInicio ? "border-[#EF4444]" : ""}`}
                  />
                  {errorFechaInicio && (
                    <p className="mt-1 text-xs text-[#DC2626]">{errorFechaInicio}</p>
                  )}
                </div>

                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="susp-revision">
                    Fecha de revisión {!esIndefinida && <span className="text-[#EF4444]">*</span>}
                  </label>
                  <input
                    id="susp-revision"
                    type="date"
                    min={fechaInicio || hoyIso}
                    disabled={esIndefinida}
                    value={esIndefinida ? "" : fechaRevision}
                    onChange={(event) => {
                      setFechaRevision(event.target.value);
                      setFechaRevisionTocada(true);
                    }}
                    onBlur={() => setFechaRevisionTocada(true)}
                    aria-invalid={Boolean(errorFechaRevision)}
                    className={`${CLASE_CAMPO_BECA} ${errorFechaRevision ? "border-[#EF4444]" : ""}`}
                  />
                  {errorFechaRevision && (
                    <p className="mt-1 text-xs text-[#DC2626]">{errorFechaRevision}</p>
                  )}
                </div>
              </div>

              <label className="flex cursor-pointer items-center gap-2 text-xs text-[#334155]">
                <input
                  type="checkbox"
                  checked={esIndefinida}
                  onChange={(event) => {
                    setEsIndefinida(event.target.checked);
                    if (event.target.checked) setFechaRevision("");
                  }}
                  className="h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
                />
                Suspensión por tiempo indefinido (sin fecha de revisión programada)
              </label>

              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="susp-justificacion">
                  Justificación institucional <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="susp-justificacion"
                  value={justificacionSusp}
                  maxLength={2000}
                  onChange={(event) => {
                    setJustificacionSusp(event.target.value);
                    if (!justificacionSuspTocada) setJustificacionSuspTocada(true);
                  }}
                  onBlur={() => setJustificacionSuspTocada(true)}
                  placeholder="Detalle que quedará registrado en el historial (mínimo 10 caracteres)."
                  aria-invalid={Boolean(errorJustificacionSusp)}
                  className={`${CLASE_AREA_BECA} min-h-[72px] ${
                    errorJustificacionSusp ? "border-[#EF4444]" : ""
                  }`}
                />
                {errorJustificacionSusp && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorJustificacionSusp}</p>
                )}
              </div>
            </div>
          )}

          {modalAccion === "reanudar" && (
            <div className="space-y-3">
              <div className="rounded-lg border border-[#BBF7D0] bg-[#F0FDF4] px-3.5 py-2.5 text-xs text-[#166534]">
                Al reanudar la beca volverá a estado Activa y se levantará la suspensión vigente.
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reanudar-justificacion">
                  Justificación de reanudación <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="reanudar-justificacion"
                  value={justificacionReanudar}
                  maxLength={2000}
                  onChange={(event) => {
                    setJustificacionReanudar(event.target.value);
                    if (!justificacionReanudarTocada) setJustificacionReanudarTocada(true);
                  }}
                  onBlur={() => setJustificacionReanudarTocada(true)}
                  placeholder="Explica cómo se cumplieron los requisitos para reactivar (mínimo 10 caracteres)."
                  aria-invalid={Boolean(errorJustificacionReanudar)}
                  className={`${CLASE_AREA_BECA} ${
                    errorJustificacionReanudar ? "border-[#EF4444]" : ""
                  }`}
                />
                {errorJustificacionReanudar && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorJustificacionReanudar}</p>
                )}
              </div>
            </div>
          )}

          {modalAccion === "revocar" && (
            <div className="space-y-4">
              <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs text-[#991B1B]">
                Esta acción es permanente e irreversible: cancelará cuotas futuras y cerrará la
                beca definitivamente.
              </div>

              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="revocar-justificacion">
                  Justificación de revocación <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="revocar-justificacion"
                  value={justificacionRevocar}
                  onChange={(event) => {
                    setJustificacionRevocar(event.target.value);
                    if (!justificacionRevocarTocada) setJustificacionRevocarTocada(true);
                    if (autorizacionOtpId) {
                      setAutorizacionOtpId(null);
                      setOtpSolicitadoAviso(null);
                      setCodigoOtp("");
                    }
                    if (errorModal) setErrorModal(null);
                  }}
                  onBlur={() => setJustificacionRevocarTocada(true)}
                  placeholder="Describe la causal definitiva de revocación (mínimo 10 caracteres)."
                  aria-invalid={Boolean(errorJustificacionRevocar)}
                  className={`${CLASE_AREA_BECA} ${
                    errorJustificacionRevocar ? "border-[#EF4444]" : ""
                  }`}
                />
                {errorJustificacionRevocar && (
                  <p className="mt-1 text-xs text-[#DC2626]">{errorJustificacionRevocar}</p>
                )}
              </div>

              <div className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]">
                    <ShieldCheck className="h-4 w-4 text-[#EA580C]" />
                    Verificación en dos pasos
                  </span>
                  <button
                    type="button"
                    onClick={() => void manejarSolicitarCodigoRevocacion()}
                    disabled={
                      solicitandoOtp ||
                      justificacionRevocar.trim().length < MIN_TEXTO_JUSTIFICACION
                    }
                    className={CLASE_BOTON_SECUNDARIO}
                  >
                    {solicitandoOtp && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                    {autorizacionOtpId ? "Reenviar código" : "Solicitar código de verificación"}
                  </button>
                </div>

                {otpSolicitadoAviso && (
                  <p className="flex items-center gap-1.5 text-[11px] font-medium text-[#15803D]">
                    <CheckCircle2 className="h-3.5 w-3.5 shrink-0" />
                    {otpSolicitadoAviso}
                  </p>
                )}

                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="revocar-codigo-otp">
                    Código de 6 dígitos <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="revocar-codigo-otp"
                    type="text"
                    inputMode="numeric"
                    maxLength={6}
                    value={codigoOtp}
                    disabled={!autorizacionOtpId}
                    onChange={(event) => {
                      const soloDigitos = event.target.value.replace(/\D/g, "").slice(0, 6);
                      setCodigoOtp(soloDigitos);
                      setCodigoOtpTocado(true);
                      if (errorModal) setErrorModal(null);
                    }}
                    onBlur={() => setCodigoOtpTocado(true)}
                    placeholder="000000"
                    aria-invalid={Boolean(errorCodigoOtp)}
                    className={`${CLASE_CAMPO_BECA} font-mono tracking-[0.25em] ${
                      errorCodigoOtp ? "border-[#EF4444]" : ""
                    }`}
                  />
                  {errorCodigoOtp ? (
                    <p className="mt-1 text-xs text-[#DC2626]">{errorCodigoOtp}</p>
                  ) : (
                    <p className="mt-1 text-[11px] text-[#64748B]">
                      {autorizacionOtpId
                        ? "Ingresa el código de 6 dígitos para confirmar la revocación."
                        : "Primero escribe la justificación y solicita el código de verificación."}
                    </p>
                  )}
                </div>
              </div>
            </div>
          )}
        </form>
      </Modal>
    </div>
  );
}
