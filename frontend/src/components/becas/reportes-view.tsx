"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import {
  AlertTriangle,
  BarChart3,
  CheckCircle2,
  ClipboardCheck,
  Download,
  ExternalLink,
  FileCheck2,
  GraduationCap,
  Loader2,
  Plus,
  RefreshCw,
  Search,
  ShieldCheck,
  Users,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import { CondicionesPermanencia } from "@/components/becas/evaluacion-permanencia";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import {
  AvisoExitoBeca,
  AvisoRolBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  SelectorPdfBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerPanelInstitucional } from "@/lib/api/ms-aud/reportes.service";
import type { PanelInstitucionalDto } from "@/lib/api/ms-aud/types";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFechaHora,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { validarPdfBeca } from "@/lib/api/ms-becas/http";
import {
  aplicarConsecuenciaPermanencia,
  confirmarEvaluacionPermanencia,
  consultarReportesAcademicos,
  evaluarReporteAcademico,
  registrarReporteAcademico,
  resolverDestinoReporte,
} from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  BecaResumenDto,
  EstadoMatricula,
  ReporteAcademicoResumenDto,
} from "@/lib/api/ms-becas/types";
import {
  calcularHuellaRevocacionBeca,
  solicitarAutorizacionOtp,
} from "@/lib/api/ms-plt/otp.service";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type {
  CarreraElegibleDto,
  ProgramaBecaResumenDto,
  UniversidadResumenDto,
} from "@/lib/api/ms-prg/types";
import {
  consultarUniversidades,
  obtenerUniversidadPorId,
} from "@/lib/api/ms-prg/universidades.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  sanitizarCodigoOtp,
  sanitizarEnteroPositivo,
  sanitizarMontoDecimal,
  validarCodigoOtp,
  validarJustificacion,
  validarPromedioPostulante,
} from "@/lib/validation/becas-form";

const TAMANO_PAGINA = 10;

type PestanaActiva = "seguimiento" | "institucionales";

type FiltroEstadoReporte = "" | "ENTREGADO" | "EN_REVISION" | "APROBADO" | "RECHAZADO";

const PILLS_ESTADO: ReadonlyArray<{ value: FiltroEstadoReporte; label: string }> = [
  { value: "", label: "Todos" },
  { value: "ENTREGADO", label: "Entregados" },
  { value: "EN_REVISION", label: "En revisión" },
  { value: "APROBADO", label: "Aprobados" },
  { value: "RECHAZADO", label: "Rechazados" },
];

export function ReportesView() {
  const {
    esCoordinador,
    esDireccion,
    esAdminFinanciero,
    esAuditor,
    esEnlaceUniversidad,
    puedeEntregarReporte,
    permissions,
    cargandoSesion,
  } = usePermisosBeca();

  const entregaUniversitaria = esEnlaceUniversidad && !esCoordinador && !esDireccion;
  const puedeVerInstitucionales =
    permissions.includes("reportes:leer_institucional") ||
    esDireccion ||
    esAuditor ||
    esCoordinador ||
    esAdminFinanciero;

  const [pestana, setPestana] = useState<PestanaActiva>("seguimiento");

  useEffect(() => {
    if (!puedeVerInstitucionales && pestana === "institucionales") {
      setPestana("seguimiento");
    }
  }, [puedeVerInstitucionales, pestana]);

  // Catálogos compartidos
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [universidades, setUniversidades] = useState<UniversidadResumenDto[]>([]);
  const [becasParaEntrega, setBecasParaEntrega] = useState<BecaResumenDto[]>([]);

  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // ---------------------- Pestaña 1: Seguimiento Académico ----------------------
  const [pagina, setPagina] = useState(1);
  const [busqueda, setBusqueda] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<FiltroEstadoReporte>("");

  const [reportes, setReportes] = useState<ReporteAcademicoResumenDto[]>([]);
  const [totalReportes, setTotalReportes] = useState(0);
  const [cargandoReportes, setCargandoReportes] = useState(true);
  const [errorReportes, setErrorReportes] = useState<unknown>(null);

  const [reporteSeleccionadoId, setReporteSeleccionadoId] = useState<string | null>(null);
  const [evaluando, setEvaluando] = useState(false);
  const [errorEvaluacion, setErrorEvaluacion] = useState<unknown>(null);

  // Confirmación de evaluación
  const [intentaConfirmar, setIntentaConfirmar] = useState(false);
  const [motivoDecision, setMotivoDecision] = useState("");
  const [siguientePaso, setSiguientePaso] = useState("");
  const [tocadosConfirm, setTocadosConfirm] = useState<Record<string, boolean>>({});
  const [modalConfirmarEval, setModalConfirmarEval] = useState<"confirmar" | "rechazar" | null>(
    null,
  );
  const [confirmandoEval, setConfirmandoEval] = useState(false);

  // Consecuencia (con OTP si REVOCACION)
  const [modalConsecuencia, setModalConsecuencia] = useState(false);
  const [revisarRevocacion, setRevisarRevocacion] = useState(false);
  const [autorizacionOtpRev, setAutorizacionOtpRev] = useState<string | null>(null);
  const [codigoOtpRev, setCodigoOtpRev] = useState("");
  const [solicitandoOtpRev, setSolicitandoOtpRev] = useState(false);
  const [aplicandoConsecuencia, setAplicandoConsecuencia] = useState(false);
  const [errorConsecuencia, setErrorConsecuencia] = useState<unknown>(null);

  // Modal registrar reporte académico (ENLACE_UNIVERSIDAD / BECARIO)
  const [modalRegistroAbierto, setModalRegistroAbierto] = useState(false);
  const [codigoBeca, setCodigoBeca] = useState("");
  const [verificandoBeca, setVerificandoBeca] = useState(false);
  const [regBecaId, setRegBecaId] = useState("");
  const [regPeriodoId, setRegPeriodoId] = useState("");
  const [regUniversidadId, setRegUniversidadId] = useState("");
  const [regPromedio, setRegPromedio] = useState("");
  const [regAprobadas, setRegAprobadas] = useState("");
  const [regReprobadas, setRegReprobadas] = useState("0");
  const [regCursando, setRegCursando] = useState("0");
  const [regCreditos, setRegCreditos] = useState("");
  const [archivoServicio, setArchivoServicio] = useState<File | null>(null);
  const [regHorasServicio, setRegHorasServicio] = useState("");
  const [regMatricula, setRegMatricula] = useState<EstadoMatricula>("MATRICULADO");
  const [regArchivo, setRegArchivo] = useState<File | null>(null);
  const [tocadosReg, setTocadosReg] = useState<Record<string, boolean>>({});
  const [registrandoReporte, setRegistrandoReporte] = useState(false);
  const [errorRegistro, setErrorRegistro] = useState<unknown>(null);

  // ---------------------- Pestaña 2: Reportes Institucionales (MS-AUD) ----------------------
  const [instProgramaId, setInstProgramaId] = useState("");
  const [instPeriodoId, setInstPeriodoId] = useState("");
  const [instUniversidadId, setInstUniversidadId] = useState("");
  const [instCarreraId, setInstCarreraId] = useState("");
  const [carrerasUniversidad, setCarrerasUniversidad] = useState<CarreraElegibleDto[]>([]);
  const [cargandoCarreras, setCargandoCarreras] = useState(false);

  const [panelInstitucional, setPanelInstitucional] =
    useState<PanelInstitucionalDto | null>(null);
  const [cargandoPanel, setCargandoPanel] = useState(false);
  const [errorPanel, setErrorPanel] = useState<unknown>(null);

  const cargarCatalogos = useCallback(async () => {
    const [progRes, perRes, univRes, becasRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
      puedeEntregarReporte
        ? consultarBecas({ estado: "ACTIVA", pagina: 1, tamanoPagina: 50 })
        : Promise.resolve(null),
    ]);

    if (progRes.status === "fulfilled") setProgramas(progRes.value.items ?? []);
    if (perRes.status === "fulfilled") setPeriodos(perRes.value ?? []);
    if (univRes.status === "fulfilled") setUniversidades(univRes.value.items ?? []);
    if (becasRes.status === "fulfilled" && becasRes.value) {
      setBecasParaEntrega(becasRes.value.items ?? []);
    }
  }, [puedeEntregarReporte]);

  useEffect(() => {
    if (!cargandoSesion && !entregaUniversitaria) void cargarCatalogos();
  }, [cargarCatalogos, cargandoSesion, entregaUniversitaria]);

  const cargarReportes = useCallback(async () => {
    setCargandoReportes(true);
    setErrorReportes(null);
    try {
      const res = await consultarReportesAcademicos({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busqueda.trim() || undefined,
        programaBecaId: programaFiltro || undefined,
        periodoAcademicoId: periodoFiltro || undefined,
        estado: estadoFiltro || undefined,
      });
      const lista = res.items ?? [];
      setReportes(lista);
      setTotalReportes(res.totalRegistros ?? 0);
      setReporteSeleccionadoId((prev) =>
        prev && lista.some((r) => r.id === prev) ? prev : (lista[0]?.id ?? null),
      );
    } catch (err) {
      setReportes([]);
      setTotalReportes(0);
      setReporteSeleccionadoId(null);
      setErrorReportes(err);
    } finally {
      setCargandoReportes(false);
    }
  }, [pagina, busqueda, programaFiltro, periodoFiltro, estadoFiltro]);

  useEffect(() => {
    if (!cargandoSesion && !entregaUniversitaria && pestana === "seguimiento") {
      void cargarReportes();
    }
  }, [pestana, cargarReportes, cargandoSesion, entregaUniversitaria]);

  const cargarPanelInstitucional = useCallback(async () => {
    if (!puedeVerInstitucionales) return;
    setCargandoPanel(true);
    setErrorPanel(null);
    try {
      const data = await obtenerPanelInstitucional({
        programaId: instProgramaId || null,
        periodoId: instPeriodoId || null,
        universidadId: instUniversidadId || null,
        carreraId: instCarreraId || null,
      });
      setPanelInstitucional(data);
    } catch (err) {
      setPanelInstitucional(null);
      setErrorPanel(err);
    } finally {
      setCargandoPanel(false);
    }
  }, [
    puedeVerInstitucionales,
    instProgramaId,
    instPeriodoId,
    instUniversidadId,
    instCarreraId,
  ]);

  useEffect(() => {
    if (pestana === "institucionales" && puedeVerInstitucionales) {
      void cargarPanelInstitucional();
    }
  }, [pestana, puedeVerInstitucionales, cargarPanelInstitucional]);

  useEffect(() => {
    setInstCarreraId("");
    if (!instUniversidadId) {
      setCarrerasUniversidad([]);
      return;
    }

    let cancelado = false;
    setCargandoCarreras(true);
    void obtenerUniversidadPorId(instUniversidadId)
      .then((detalle) => {
        if (!cancelado) setCarrerasUniversidad(detalle.carreras ?? []);
      })
      .catch(() => {
        if (!cancelado) setCarrerasUniversidad([]);
      })
      .finally(() => {
        if (!cancelado) setCargandoCarreras(false);
      });

    return () => {
      cancelado = true;
    };
  }, [instUniversidadId]);

  const seleccionado = useMemo(
    () => reportes.find((r) => r.id === reporteSeleccionadoId) ?? null,
    [reportes, reporteSeleccionadoId],
  );

  useEffect(() => {
    setModalConfirmarEval(null);
    setModalConsecuencia(false);
    setRevisarRevocacion(false);
    setIntentaConfirmar(false);
    setMotivoDecision("");
    setSiguientePaso("");
    setTocadosConfirm({});
    setErrorEvaluacion(null);
    setErrorConsecuencia(null);
    setAutorizacionOtpRev(null);
    setCodigoOtpRev("");
  }, [seleccionado?.id, seleccionado?.evaluacion?.consecuenciaAplicada]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaUniversidades = useMemo(() => {
    const mapa = new Map<string, string>();
    universidades.forEach((u) => mapa.set(u.id, u.nombre));
    return mapa;
  }, [universidades]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    universidades.forEach((u) => mapa.set(u.id, u.nombre));
    reportes.forEach((r) => mapa.set(r.becaId, referenciaBeca(r)));
    return mapa;
  }, [programas, periodos, universidades, reportes]);

  const kpisSeguimiento = useMemo(() => {
    const pendientes = reportes.filter(
      (r) => r.estado === "ENTREGADO" || r.estado === "EN_REVISION",
    ).length;
    const cumplen = reportes.filter((r) => r.evaluacion?.cumpleCondiciones === true).length;
    const riesgo = reportes.filter((r) => r.evaluacion?.cumpleCondiciones === false).length;
    return { pendientes, cumplen, riesgo };
  }, [reportes]);

  const medidaRecomendada = seleccionado?.evaluacion?.consecuenciaRecomendada;
  const exigeMotivoDetallado = medidaRecomendada === "SUSPENSION" || medidaRecomendada === "REVOCACION";
  const errorMotivoDecision = validarJustificacion(
    motivoDecision,
    intentaConfirmar && exigeMotivoDetallado ? 10 : 1,
    "El motivo de la decisión",
    1000,
  );
  const errorSiguientePaso = validarJustificacion(
    siguientePaso,
    1,
    "El siguiente paso para el becario",
    1000,
  );
  const errorOtpRev = validarCodigoOtp(codigoOtpRev);
  const errorRegPromedio = validarPromedioPostulante(regPromedio);

  // ---------------------- Handlers Seguimiento ----------------------
  async function manejarEvaluar() {
    if (!seleccionado) return;
    setEvaluando(true);
    setErrorEvaluacion(null);
    try {
      await evaluarReporteAcademico(seleccionado.becaId, seleccionado.id);
      setMensajeExito(
        `Evaluación de permanencia calculada para ${referenciaBeca(seleccionado)}.`,
      );
      await cargarReportes();
    } catch (err) {
      setErrorEvaluacion(err);
    } finally {
      setEvaluando(false);
    }
  }

  function intentarConfirmarEvaluacion(tipo: "confirmar" | "rechazar") {
    setTocadosConfirm({ motivo: true, siguiente: true });
    setErrorEvaluacion(null);
    setIntentaConfirmar(tipo === "confirmar");
    const minimo = tipo === "confirmar" && exigeMotivoDetallado ? 10 : 1;
    if (validarJustificacion(motivoDecision, minimo, "El motivo de la decisión", 1000) || errorSiguientePaso) return;
    setModalConfirmarEval(tipo);
  }

  async function ejecutarConfirmacionEvaluacion() {
    if (!seleccionado || !modalConfirmarEval) return;
    setConfirmandoEval(true);
    setErrorEvaluacion(null);
    try {
      const confirmar = modalConfirmarEval === "confirmar";
      await confirmarEvaluacionPermanencia(seleccionado.becaId, seleccionado.id, {
        confirmar,
        motivoDecision: motivoDecision.trim(),
        siguientePasoBecario: siguientePaso.trim(),
      });
      setModalConfirmarEval(null);
      setMensajeExito(
        confirmar
          ? `Evaluación de permanencia confirmada para ${referenciaBeca(seleccionado)}.`
          : `Evaluación rechazada para ${referenciaBeca(seleccionado)}.`,
      );
      await cargarReportes();
    } catch (err) {
      setModalConfirmarEval(null);
      setErrorEvaluacion(err);
    } finally {
      setConfirmandoEval(false);
    }
  }

  function abrirModalConsecuencia() {
    if (!revisarRevocacion) setAutorizacionOtpRev(null);
    setCodigoOtpRev("");
    setErrorConsecuencia(null);
    setModalConsecuencia(true);
  }

  async function manejarSolicitarOtpRevocacion() {
    if (!seleccionado?.evaluacion) return;
    setCodigoOtpRev("");
    setAutorizacionOtpRev(null);
    setSolicitandoOtpRev(true);
    setErrorConsecuencia(null);
    try {
      const justificacion = (seleccionado.evaluacion.motivoDecision ?? "").trim();
      if (!justificacion) {
        throw new Error(
          "La evaluación confirmada no tiene una justificación registrada para autorizar la revocación.",
        );
      }
      const huellaPayload = await calcularHuellaRevocacionBeca(
        seleccionado.becaId,
        justificacion,
      );
      const respuesta = await solicitarAutorizacionOtp({
        operacion: "REVOCAR_BECA",
        recursoTipo: "BECA",
        recursoId: seleccionado.becaId,
        huellaPayload,
      });
      setAutorizacionOtpRev(respuesta.autorizacionOtpId);
      setMensajeExito(
        "Enviamos un código de verificación de 6 dígitos a tu correo para autorizar la revocación definitiva.",
      );
    } catch (err) {
      setErrorConsecuencia(err);
    } finally {
      setSolicitandoOtpRev(false);
    }
  }

  async function manejarAplicarConsecuencia() {
    if (!seleccionado?.evaluacion) return;
    const esRevocacion = seleccionado.evaluacion.consecuenciaRecomendada === "REVOCACION";
    if (esRevocacion && !revisarRevocacion) {
      if (!autorizacionOtpRev) {
        setErrorConsecuencia(
          new Error("Primero solicita el código de verificación en dos pasos."),
        );
        return;
      }
      if (errorOtpRev) {
        setErrorConsecuencia(new Error(errorOtpRev));
        return;
      }
    }

    setAplicandoConsecuencia(true);
    setErrorConsecuencia(null);
    try {
      await aplicarConsecuenciaPermanencia(
        seleccionado.becaId,
        seleccionado.id,
        { codigoOtp: esRevocacion && !revisarRevocacion ? codigoOtpRev.trim() : null },
        esRevocacion && autorizacionOtpRev
          ? { autorizacionOtpId: autorizacionOtpRev }
          : undefined,
      );
      setModalConsecuencia(false);
      setRevisarRevocacion(false);
      setMensajeExito(
        `Consecuencia aplicada correctamente sobre ${referenciaBeca(seleccionado)}.`,
      );
      await cargarReportes();
    } catch (err) {
      if (esRevocacion) {
        // Un corte de red puede producirse después del consumo del código.
        // La recuperación debe consultar el intento durable, sin reenviar el código.
        const incierto = !(err instanceof ApiProblemError) || err.status === 0 || err.status >= 500;
        setRevisarRevocacion(incierto);
        if (!incierto) setAutorizacionOtpRev(null);
        if (incierto || (err instanceof ApiProblemError && err.status === 409)) {
          await cargarReportes();
        }
      }
      setErrorConsecuencia(err);
    } finally {
      setCodigoOtpRev("");
      setAplicandoConsecuencia(false);
    }
  }

  async function verificarBeca() {
    setVerificandoBeca(true);
    setErrorRegistro(null);
    setRegBecaId("");
    try {
      const destino = await resolverDestinoReporte(codigoBeca.trim());
      setRegBecaId(destino.becaId);
      setRegPeriodoId(destino.periodoAcademicoId);
      setRegUniversidadId(destino.universidadAliadaId);
    } catch (err) {
      setErrorRegistro(err);
    } finally {
      setVerificandoBeca(false);
    }
  }

  async function manejarRegistrarReporte(event: FormEvent) {
    event.preventDefault();
    if (entregaUniversitaria && !regBecaId) {
      if (!verificandoBeca && codigoBeca.trim()) await verificarBeca();
      return;
    }
    setTocadosReg({ promedio: true });
    setErrorRegistro(null);

    try {
      if (!regBecaId) throw new Error("Selecciona la beca correspondiente.");
      if (!regPeriodoId) throw new Error("Selecciona el periodo académico.");
      if (!regUniversidadId) throw new Error("Selecciona la universidad aliada.");
      if (errorRegPromedio) throw new Error(errorRegPromedio);

      const aprobadas = Number.parseInt(regAprobadas || "0", 10);
      const reprobadas = Number.parseInt(regReprobadas || "0", 10);
      const cursando = Number.parseInt(regCursando || "0", 10);
      const creditos = Number.parseInt(regCreditos || "0", 10);
      const horas = regHorasServicio.trim()
        ? Number.parseInt(regHorasServicio, 10)
        : null;

      if (creditos > 0 && aprobadas === 0) {
        throw new Error("No se pueden registrar créditos aprobados sin materias aprobadas.");
      }
      if (cursando > 0 && regMatricula !== "MATRICULADO") {
        throw new Error("Solo un estudiante matriculado puede tener materias en curso.");
      }
      if (!regArchivo) {
        throw new Error("Adjunta la constancia de notas en formato PDF.");
      }
      const errorPdf = await validarPdfBeca(regArchivo);
      if (errorPdf) throw new Error(errorPdf);

      setRegistrandoReporte(true);
      await registrarReporteAcademico(regBecaId, {
        periodoAcademicoId: regPeriodoId,
        universidadAliadaId: regUniversidadId,
        promedioPeriodo: Number(regPromedio),
        materiasAprobadas: aprobadas,
        materiasReprobadas: reprobadas,
        materiasCursando: cursando,
        creditosAprobados: creditos,
        estadoMatricula: regMatricula,
        horasServicioCumplidas: horas,
        archivoServicio,
        archivo: regArchivo,
      });

      setModalRegistroAbierto(false);
      setMensajeExito("Reporte académico registrado correctamente.");
      if (!entregaUniversitaria) await cargarReportes();
    } catch (err) {
      setErrorRegistro(err);
    } finally {
      setRegistrandoReporte(false);
    }
  }

  function manejarExportarInstitucionalCsv() {
    if (!panelInstitucional) return;
    const encabezados = ["Programa de Beca", "Postulantes", "Becarios Activos"];
    const filas = panelInstitucional.porPrograma.map((item) => [
      mapaProgramas.get(item.programaBecaId) ?? "Programa de beca",
      item.postulantes,
      item.becariosActivos,
    ]);
    descargarCsv("reporte-institucional-becas", encabezados, filas, ";");
  }

  const errorReportesHumanizado = useMemo(
    () => (errorReportes ? humanizarErrorServidor(errorReportes, mapaNombresErrores) : null),
    [errorReportes, mapaNombresErrores],
  );
  const errorEvaluacionHumanizado = useMemo(
    () =>
      errorEvaluacion ? humanizarErrorServidor(errorEvaluacion, mapaNombresErrores) : null,
    [errorEvaluacion, mapaNombresErrores],
  );
  const errorConsecuenciaHumanizado = useMemo(
    () =>
      errorConsecuencia
        ? humanizarErrorServidor(errorConsecuencia, mapaNombresErrores)
        : null,
    [errorConsecuencia, mapaNombresErrores],
  );
  const errorRegistroHumanizado = useMemo(
    () => (errorRegistro ? humanizarErrorServidor(errorRegistro, mapaNombresErrores) : null),
    [errorRegistro, mapaNombresErrores],
  );
  const errorPanelHumanizado = useMemo(
    () => (errorPanel ? humanizarErrorServidor(errorPanel, mapaNombresErrores) : null),
    [errorPanel, mapaNombresErrores],
  );

  const esRevocacionRecomendada = medidaRecomendada === "REVOCACION";

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Seguimiento Académico y Reportes
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            {entregaUniversitaria
              ? "Verifica el código de la beca y entrega la constancia de notas del periodo vigente."
              : "Evalúa el cumplimiento de permanencia por periodo y consulta los indicadores institucionales consolidados."}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {!entregaUniversitaria && (
            <button
              type="button"
              onClick={() =>
                void (pestana === "seguimiento"
                  ? cargarReportes()
                  : cargarPanelInstitucional())
              }
              disabled={cargandoReportes || cargandoPanel}
              className={CLASE_BOTON_SECUNDARIO}
            >
              <RefreshCw
                className={`h-3.5 w-3.5 ${
                  cargandoReportes || cargandoPanel ? "animate-spin" : ""
                }`}
              />
              Actualizar
            </button>
          )}

          {pestana === "seguimiento" && puedeEntregarReporte && !cargandoSesion && (
            <button
              type="button"
              onClick={() => {
                setCodigoBeca("");
                setRegBecaId(entregaUniversitaria ? "" : becasParaEntrega[0]?.becaId ?? "");
                setRegPeriodoId(periodos.find((p) => p.esActual)?.id ?? periodos[0]?.id ?? "");
                setRegUniversidadId(universidades[0]?.id ?? "");
                setRegPromedio("");
                setRegAprobadas("");
                setRegReprobadas("0");
                setRegCursando("0");
                setRegCreditos("");
                setRegHorasServicio("");
                setArchivoServicio(null);
                setRegMatricula("MATRICULADO");
                setRegArchivo(null);
                setTocadosReg({});
                setErrorRegistro(null);
                setModalRegistroAbierto(true);
              }}
              className={CLASE_BOTON_PRIMARIO}
            >
              <Plus className="h-4 w-4" />
              Registrar reporte académico
            </button>
          )}
        </div>
      </section>

      {/* Selector de 2 pestañas DDD */}
      {puedeVerInstitucionales && (
        <div className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs">
          <button
            type="button"
            onClick={() => setPestana("seguimiento")}
            className={`inline-flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-xs font-semibold transition-colors sm:text-sm ${
              pestana === "seguimiento"
                ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                : "border-transparent text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
            }`}
          >
            <ClipboardCheck className="h-4 w-4" />
            Seguimiento académico y permanencia
          </button>
          <button
            type="button"
            onClick={() => setPestana("institucionales")}
            className={`inline-flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-xs font-semibold transition-colors sm:text-sm ${
              pestana === "institucionales"
                ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                : "border-transparent text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
            }`}
          >
            <BarChart3 className="h-4 w-4" />
            Reportes institucionales
          </button>
        </div>
      )}

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {/* ====================== PESTAÑA 1: SEGUIMIENTO ACADÉMICO ====================== */}
      {!entregaUniversitaria && pestana === "seguimiento" && (
        <div className="space-y-6">
          {!cargandoSesion && !esCoordinador && !esEnlaceUniversidad && (
            <AvisoRolBeca mensaje="Estás consultando el seguimiento académico en modo de solo lectura. La evaluación y confirmación de permanencia corresponde a Coordinación de Programa." />
          )}

          {/* 4 KPIs */}
          <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KpiCard
              label="Reportes encontrados"
              value={String(totalReportes)}
              accentColor="blue"
              icon={
                <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#EFF6FF] text-[#2563EB]">
                  <FileCheck2 className="h-4 w-4" />
                </span>
              }
              footer={<span className="text-[#64748B]">Según los filtros actuales</span>}
            />
            <KpiCard
              label="Por evaluar"
              value={String(kpisSeguimiento.pendientes)}
              accentColor="amber"
              icon={
                <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEF3C7] text-[#D97706]">
                  <ClipboardCheck className="h-4 w-4" />
                </span>
              }
              footer={<span className="text-[#64748B]">Entregados o en revisión en página</span>}
            />
            <KpiCard
              label="Cumplen permanencia"
              value={String(kpisSeguimiento.cumplen)}
              accentColor="emerald"
              icon={
                <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#DCFCE7] text-[#15803D]">
                  <CheckCircle2 className="h-4 w-4" />
                </span>
              }
              footer={<span className="text-[#64748B]">Evaluados satisfactoriamente en página</span>}
            />
            <KpiCard
              label="En riesgo / consecuencia"
              value={String(kpisSeguimiento.riesgo)}
              accentColor="orange"
              icon={
                <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEE2E2] text-[#DC2626]">
                  <AlertTriangle className="h-4 w-4" />
                </span>
              }
              footer={<span className="text-[#64748B]">Con incumplimiento detectado en página</span>}
            />
          </section>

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
                aria-label="Filtrar por periodo académico"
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

          {Boolean(errorReportesHumanizado) && (
            <ProblemAlert
              error={errorReportesHumanizado}
              onDismiss={() => setErrorReportes(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {cargandoReportes ? (
            <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
              <Skeleton className="h-96 rounded-xl lg:col-span-7" />
              <Skeleton className="h-96 rounded-xl lg:col-span-5" />
            </div>
          ) : reportes.length === 0 && !errorReportes ? (
            <div className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
              <EmptyState
                icon={<FileCheck2 className="h-5 w-5" />}
                title="No se encontraron reportes académicos"
                description={
                  busqueda || periodoFiltro || programaFiltro || estadoFiltro
                    ? "Ajusta los filtros para consultar otros reportes académicos."
                    : "Aún no hay constancias académicas registradas dentro del alcance de tu cuenta."
                }
              />
            </div>
          ) : reportes.length > 0 ? (
            <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-12">
              <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs lg:col-span-7">
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[640px] border-collapse text-left">
                    <thead>
                      <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                        <th className="px-4 py-3">Beca / Documento</th>
                        <th className="px-4 py-3">Universidad</th>
                        <th className="px-4 py-3">Promedio</th>
                        <th className="px-4 py-3">Matrícula</th>
                        <th className="px-4 py-3">Estado</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#F1F5F9] text-sm">
                      {reportes.map((rep) => {
                        const activo = rep.id === reporteSeleccionadoId;
                        const cumple = rep.evaluacion?.cumpleCondiciones;
                        return (
                          <tr
                            key={rep.id}
                            onClick={() => setReporteSeleccionadoId(rep.id)}
                            className={`cursor-pointer transition-colors ${
                              activo
                                ? "border-l-4 border-l-[#F97316] bg-[#FFF7ED]/70"
                                : "border-l-4 border-l-transparent hover:bg-[#F8FAFC]"
                            }`}
                          >
                            <td className="px-4 py-3.5">
                              <div className="font-semibold text-[#0F172A]">
                                {codigoVisible(rep.codigoBeca) ||
                                  rep.nombrePrograma || mapaProgramas.get(rep.programaBecaId) || "Programa de beca"}
                              </div>
                              <div className="text-xs text-[#64748B]">
                                {rep.numeroDocumentoEstudiante || "Documento registrado"}
                              </div>
                            </td>
                            <td className="px-4 py-3.5 text-xs text-[#475569]">
                              {mapaUniversidades.get(rep.universidadAliadaId) ??
                                "Universidad aliada"}
                            </td>
                            <td className="px-4 py-3.5 text-xs font-semibold tabular-nums">
                              <span
                                className={
                                  cumple === false
                                    ? "text-[#DC2626]"
                                    : cumple === true
                                      ? "text-[#15803D]"
                                      : "text-[#0F172A]"
                                }
                              >
                                {rep.promedioPeriodo.toFixed(2)} / 20
                              </span>
                            </td>
                            <td className="px-4 py-3.5 text-xs text-[#475569]">
                              {etiquetaCodigo(rep.estadoMatricula)}
                            </td>
                            <td className="px-4 py-3.5">
                              <Badge variant={varianteEstado(rep.estado)}>
                                {etiquetaCodigo(rep.estado)}
                              </Badge>
                              {rep.entregaTardia && (
                                <span className="mt-1 block text-[10px] font-semibold text-[#B45309]">
                                  Entrega tardía
                                </span>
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
                  totalRegistros={totalReportes}
                  onChangePagina={setPagina}
                  etiquetaEntidad="reportes"
                />
              </section>

              {/* Panel derecho: Evaluación de permanencia */}
              <aside className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs lg:sticky lg:top-6 lg:col-span-5">
                {seleccionado ? (
                  <div className="space-y-4">
                    <div className="border-b border-[#F1F5F9] pb-3">
                      <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                        Evaluación de permanencia · {referenciaBeca(seleccionado)}
                      </p>
                      <h2 className="mt-1 font-display text-base font-bold text-[#0F172A]">
                        {seleccionado.nombrePrograma ||
                          mapaProgramas.get(seleccionado.programaBecaId) ||
                          "Programa de beca"}
                      </h2>
                      <p className="mt-0.5 text-xs text-[#64748B]">
                        {mapaUniversidades.get(seleccionado.universidadAliadaId) ??
                          "Universidad aliada"}{" "}
                        · {mapaPeriodos.get(seleccionado.periodoAcademicoId) ?? "Periodo"}
                      </p>
                      {seleccionado.urlComprobanteNotasFirebase && (
                        <a
                          href={seleccionado.urlComprobanteNotasFirebase}
                          target="_blank"
                          rel="noreferrer"
                          className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                          Ver constancia académica (PDF)
                        </a>
                      )}
                    </div>

                    {Boolean(errorEvaluacionHumanizado) && (
                      <ProblemAlert
                        error={errorEvaluacionHumanizado}
                        onDismiss={() => setErrorEvaluacion(null)}
                        ocultarMetadatosTecnicos
                      />
                    )}

                    {/* Resumen académico entregado */}
                    <div className="grid grid-cols-3 gap-2 text-center text-xs">
                      <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-2.5">
                        <p className="text-[#64748B]">Aprobadas</p>
                        <p className="mt-0.5 font-bold text-[#0F172A] tabular-nums">
                          {seleccionado.materiasAprobadas}
                        </p>
                      </div>
                      <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-2.5">
                        <p className="text-[#64748B]">Reprobadas</p>
                        <p className="mt-0.5 font-bold text-[#0F172A] tabular-nums">
                          {seleccionado.materiasReprobadas}
                        </p>
                      </div>
                      <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-2.5">
                        <p className="text-[#64748B]">Créditos</p>
                        <p className="mt-0.5 font-bold text-[#0F172A] tabular-nums">
                          {seleccionado.creditosAprobados}
                        </p>
                      </div>
                    </div>

                    {seleccionado.evaluacion === null ? (
                      <div className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs text-[#475569]">
                        <p>
                          La evaluación usará las condiciones de permanencia vigentes al otorgar la beca.
                        </p>
                        {esCoordinador && (
                          <button
                            type="button"
                            onClick={() => void manejarEvaluar()}
                            disabled={evaluando}
                            className={CLASE_BOTON_PRIMARIO + " w-full"}
                          >
                            {evaluando && <Loader2 className="h-4 w-4 animate-spin" />}
                            Evaluar cumplimiento de permanencia
                          </button>
                        )}
                      </div>
                    ) : (
                      <div className="space-y-4">
                        <CondicionesPermanencia evaluacion={seleccionado.evaluacion} />

                        <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
                          <div>
                            <p className="text-[#64748B]">Estado de evaluación</p>
                            <Badge
                              variant={varianteEstado(
                                seleccionado.evaluacion.estadoConfirmacion,
                              )}
                            >
                              {etiquetaCodigo(seleccionado.evaluacion.estadoConfirmacion)}
                            </Badge>
                          </div>
                          {seleccionado.evaluacion.estadoConfirmacion !== "RECHAZADA" &&
                            !seleccionado.evaluacion.consecuenciaAplicada &&
                            seleccionado.evaluacion.consecuenciaRecomendada && (
                            <div className="text-right">
                              <p className="text-[#64748B]">Consecuencia recomendada</p>
                              <p className="font-bold text-[#0F172A]">
                                {etiquetaCodigo(
                                  seleccionado.evaluacion.consecuenciaRecomendada,
                                )}
                              </p>
                            </div>
                          )}
                        </div>

                        {seleccionado.evaluacion.estadoConfirmacion !== "PENDIENTE_CONFIRMACION" && (
                          <dl className="space-y-2 rounded-lg border border-[#E2E8F0] p-3 text-xs text-[#475569]">
                            <div>
                              <dt className="font-semibold text-[#0F172A]">Motivo de la decisión</dt>
                              <dd className="mt-1 whitespace-pre-wrap break-words">{textoVisible(seleccionado.evaluacion.motivoDecision, "—")}</dd>
                            </div>
                            <div>
                              <dt className="font-semibold text-[#0F172A]">Siguiente paso para el becario</dt>
                              <dd className="mt-1 whitespace-pre-wrap break-words">{textoVisible(seleccionado.evaluacion.siguientePasoBecario, "—")}</dd>
                            </div>
                          </dl>
                        )}

                        {/* Confirmación */}
                        {esCoordinador &&
                          seleccionado.evaluacion.estadoConfirmacion ===
                            "PENDIENTE_CONFIRMACION" && (
                            <div className="space-y-3 border-t border-[#F1F5F9] pt-3">
                              <div>
                                <label
                                  htmlFor="motivo-eval"
                                  className={CLASE_ETIQUETA_BECA}
                                >
                                  Motivo de decisión{" "}
                                  <span className="text-[#EF4444]">*</span>
                                </label>
                                <textarea
                                  id="motivo-eval"
                                  maxLength={1000}
                                  value={motivoDecision}
                                  onChange={(event) =>
                                    setMotivoDecision(event.target.value)
                                  }
                                  onBlur={() =>
                                    setTocadosConfirm((prev) => ({
                                      ...prev,
                                      motivo: true,
                                    }))
                                  }
                                  placeholder="Detalla el criterio académico de la evaluación..."
                                  className={CLASE_AREA_BECA}
                                />
                                {tocadosConfirm.motivo && errorMotivoDecision && (
                                  <p className="mt-1 text-xs font-medium text-[#DC2626]">
                                    {errorMotivoDecision}
                                  </p>
                                )}
                              </div>

                              <div>
                                <label
                                  htmlFor="siguiente-paso"
                                  className={CLASE_ETIQUETA_BECA}
                                >
                                  Siguiente paso para el becario{" "}
                                  <span className="text-[#EF4444]">*</span>
                                </label>
                                <textarea
                                  id="siguiente-paso"
                                  maxLength={1000}
                                  value={siguientePaso}
                                  onChange={(event) =>
                                    setSiguientePaso(event.target.value)
                                  }
                                  onBlur={() =>
                                    setTocadosConfirm((prev) => ({
                                      ...prev,
                                      siguiente: true,
                                    }))
                                  }
                                  placeholder="Indica las metas o instrucciones para el siguiente periodo..."
                                  className={CLASE_AREA_BECA}
                                />
                                {tocadosConfirm.siguiente && errorSiguientePaso && (
                                  <p className="mt-1 text-xs font-medium text-[#DC2626]">
                                    {errorSiguientePaso}
                                  </p>
                                )}
                              </div>

                              <div className="grid grid-cols-2 gap-2">
                                <button
                                  type="button"
                                  onClick={() =>
                                    intentarConfirmarEvaluacion("rechazar")
                                  }
                                  className={CLASE_BOTON_PELIGRO}
                                >
                                  Rechazar evaluación
                                </button>
                                <button
                                  type="button"
                                  onClick={() =>
                                    intentarConfirmarEvaluacion("confirmar")
                                  }
                                  className={CLASE_BOTON_PRIMARIO}
                                >
                                  Confirmar evaluación
                                </button>
                              </div>
                            </div>
                          )}

                        {/* Aplicación de consecuencia */}
                        {esCoordinador &&
                          seleccionado.evaluacion.estadoConfirmacion === "CONFIRMADA" &&
                          !seleccionado.evaluacion.consecuenciaAplicada &&
                          !seleccionado.evaluacion.cumpleCondiciones &&
                          seleccionado.evaluacion.consecuenciaRecomendada && (
                            <div className="space-y-2 border-t border-[#F1F5F9] pt-3">
                              <button
                                type="button"
                                onClick={abrirModalConsecuencia}
                                className="inline-flex h-10 w-full items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C]"
                              >
                                <ShieldCheck className="h-4 w-4" />
                                Aplicar consecuencia:{" "}
                                {etiquetaCodigo(
                                  seleccionado.evaluacion.consecuenciaRecomendada,
                                )}
                              </button>
                            </div>
                          )}

                        {seleccionado.evaluacion.consecuenciaAplicada && (
                          <div className="rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-3 py-2 text-xs font-medium text-[#166534]">
                            Consecuencia aplicada:{" "}
                            <strong>
                              {etiquetaCodigo(
                                seleccionado.evaluacion.consecuenciaAplicada,
                              )}
                            </strong>
                          </div>
                        )}
                      </div>
                    )}
                  </div>
                ) : (
                  <p className="text-xs text-[#64748B]">
                    Selecciona un reporte académico para revisar su evaluación.
                  </p>
                )}
              </aside>
            </div>
          ) : null}
        </div>
      )}

      {/* ====================== PESTAÑA 2: REPORTES INSTITUCIONALES (MS-AUD) ====================== */}
      {pestana === "institucionales" && puedeVerInstitucionales && (
        <div className="space-y-6">
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
            <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
              <div>
                <h2 className="text-sm font-bold text-[#0F172A]">
                  Filtros institucionales
                </h2>
                <p className="text-xs text-[#64748B]">
                  Consulta cifras consolidadas en tiempo real por programa, periodo, universidad
                  y carrera.
                </p>
              </div>
              <button
                type="button"
                onClick={manejarExportarInstitucionalCsv}
                disabled={!panelInstitucional || panelInstitucional.porPrograma.length === 0}
                className={CLASE_BOTON_SECUNDARIO}
              >
                <Download className="h-3.5 w-3.5" />
                Exportar resumen (CSV)
              </button>
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label className={CLASE_ETIQUETA_BECA}>Programa de beca</label>
                <select
                  value={instProgramaId}
                  onChange={(event) => setInstProgramaId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Todos los programas</option>
                  {programas.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.nombre}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className={CLASE_ETIQUETA_BECA}>Periodo académico</label>
                <select
                  value={instPeriodoId}
                  onChange={(event) => setInstPeriodoId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Todos los periodos</option>
                  {periodos.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.codigo} · {p.nombre}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className={CLASE_ETIQUETA_BECA}>Universidad aliada</label>
                <select
                  value={instUniversidadId}
                  onChange={(event) => setInstUniversidadId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Todas las universidades</option>
                  {universidades.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.nombre}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className={CLASE_ETIQUETA_BECA}>Carrera elegible</label>
                <select
                  value={instCarreraId}
                  onChange={(event) => setInstCarreraId(event.target.value)}
                  disabled={!instUniversidadId || cargandoCarreras}
                  className={`${CLASE_CAMPO_BECA} disabled:bg-[#F1F5F9] disabled:text-[#94A3B8]`}
                >
                  <option value="">
                    {instUniversidadId
                      ? cargandoCarreras
                        ? "Cargando carreras..."
                        : "Todas las carreras"
                      : "Selecciona una universidad"}
                  </option>
                  {carrerasUniversidad.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.nombre}
                    </option>
                  ))}
                </select>
              </div>
            </div>
          </section>

          {Boolean(errorPanelHumanizado) && (
            <ProblemAlert
              error={errorPanelHumanizado}
              onDismiss={() => setErrorPanel(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {cargandoPanel ? (
            <div className="space-y-4">
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
                <Skeleton className="h-28 rounded-xl" />
                <Skeleton className="h-28 rounded-xl" />
                <Skeleton className="h-28 rounded-xl" />
              </div>
              <Skeleton className="h-64 rounded-xl" />
            </div>
          ) : panelInstitucional ? (
            <>
              <section className="grid grid-cols-1 gap-4 sm:grid-cols-3">
                <KpiCard
                  label="Total postulantes"
                  value={String(panelInstitucional.totalPostulantes)}
                  accentColor="blue"
                  icon={
                    <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#EFF6FF] text-[#2563EB]">
                      <Users className="h-4 w-4" />
                    </span>
                  }
                  footer={
                    <span className="text-[#64748B]">
                      Fecha de corte: {formatearFechaHora(panelInstitucional.fechaCorte)}
                    </span>
                  }
                />
                <KpiCard
                  label="Becarios activos"
                  value={String(panelInstitucional.becariosActivos)}
                  accentColor="emerald"
                  icon={
                    <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#DCFCE7] text-[#15803D]">
                      <GraduationCap className="h-4 w-4" />
                    </span>
                  }
                  footer={<span className="text-[#64748B]">Según filtros aplicados</span>}
                />
                <KpiCard
                  label="Programas con métricas"
                  value={String(panelInstitucional.porPrograma.length)}
                  accentColor="orange"
                  icon={
                    <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                      <BarChart3 className="h-4 w-4" />
                    </span>
                  }
                  footer={<span className="text-[#64748B]">Cifras consolidadas</span>}
                />
              </section>

              {/* Balance presupuestario por moneda */}
              <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
                <div className="border-b border-[#E2E8F0] px-5 py-4">
                  <h3 className="font-display text-base font-bold text-[#0F172A]">
                    Balance presupuestario por moneda
                  </h3>
                </div>
                {panelInstitucional.balances.length === 0 ? (
                  <div className="p-6">
                    <EmptyState
                      icon={<BarChart3 className="h-5 w-5" />}
                      title="Sin movimientos presupuestarios consolidados"
                      description="Ajusta los filtros de programa, periodo o universidad para consultar otro corte."
                    />
                  </div>
                ) : (
                  <div className="grid grid-cols-1 gap-4 p-5 md:grid-cols-2">
                    {panelInstitucional.balances.map((bal) => (
                      <div
                        key={bal.moneda}
                        className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4"
                      >
                        <div className="flex items-center justify-between">
                          <span className="text-sm font-bold text-[#0F172A]">
                            Moneda: {bal.moneda}
                          </span>
                          <Badge variant="info">
                            {bal.porcentajeEjecutado.toFixed(2)}% ejecutado
                          </Badge>
                        </div>

                        <div className="h-2.5 overflow-hidden rounded-full bg-[#E2E8F0]">
                          <div
                            className="h-full rounded-full bg-[#F97316] transition-all"
                            style={{
                              width: `${Math.min(100, Math.max(0, bal.porcentajeEjecutado))}%`,
                            }}
                          />
                        </div>

                        <div className="grid grid-cols-3 gap-2 text-xs">
                          <div>
                            <p className="text-[#64748B]">Asignado</p>
                            <p className="font-bold text-[#0F172A] tabular-nums">
                              {formatearMonedaUsd(bal.presupuestoAsignado)}
                            </p>
                          </div>
                          <div>
                            <p className="text-[#64748B]">Desembolsado</p>
                            <p className="font-bold text-[#15803D] tabular-nums">
                              {formatearMonedaUsd(bal.montoDesembolsado)}
                            </p>
                          </div>
                          <div>
                            <p className="text-[#64748B]">Por ejecutar</p>
                            <p className="font-bold text-[#475569] tabular-nums">
                              {formatearMonedaUsd(bal.saldoPorEjecutar)}
                            </p>
                          </div>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </section>

              {/* Desglose por programa */}
              <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
                <div className="border-b border-[#E2E8F0] px-5 py-4">
                  <h3 className="font-display text-base font-bold text-[#0F172A]">
                    Desglose por programa de beca
                  </h3>
                </div>
                {panelInstitucional.porPrograma.length === 0 ? (
                  <div className="p-6 text-xs text-[#64748B]">
                    No hay métricas por programa para los filtros seleccionados.
                  </div>
                ) : (
                  <div className="overflow-x-auto">
                    <table className="w-full min-w-[540px] border-collapse text-left">
                      <thead>
                        <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          <th className="px-5 py-3">Programa de beca</th>
                          <th className="px-5 py-3 text-right">Postulantes</th>
                          <th className="px-5 py-3 text-right">Becarios activos</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[#F1F5F9] text-sm">
                        {panelInstitucional.porPrograma.map((row) => (
                          <tr key={row.programaBecaId} className="hover:bg-[#F8FAFC]">
                            <td className="px-5 py-3 font-semibold text-[#0F172A]">
                              {mapaProgramas.get(row.programaBecaId) ?? "Programa de beca"}
                            </td>
                            <td className="px-5 py-3 text-right tabular-nums text-[#475569]">
                              {row.postulantes}
                            </td>
                            <td className="px-5 py-3 text-right font-semibold tabular-nums text-[#15803D]">
                              {row.becariosActivos}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>
            </>
          ) : null}
        </div>
      )}

      {/* Modal confirmar evaluación */}
      <Modal
        open={Boolean(modalConfirmarEval)}
        onClose={() => { if (!confirmandoEval) setModalConfirmarEval(null); }}
        title={
          modalConfirmarEval === "confirmar"
            ? "Confirmar evaluación de permanencia"
            : "Rechazar evaluación de permanencia"
        }
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalConfirmarEval(null)}
              disabled={confirmandoEval}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void ejecutarConfirmacionEvaluacion()}
              disabled={confirmandoEval}
              className={
                modalConfirmarEval === "confirmar"
                  ? CLASE_BOTON_PRIMARIO
                  : "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-50"
              }
            >
              {confirmandoEval && <Loader2 className="h-4 w-4 animate-spin" />}
              {modalConfirmarEval === "confirmar" ? "Confirmar" : "Rechazar"}
            </button>
          </>
        }
      >
        <p className="text-sm text-[#475569]">
          {modalConfirmarEval === "confirmar"
            ? `Se confirmará oficialmente la evaluación de permanencia de ${referenciaBeca(seleccionado)}.`
            : `Se rechazará la evaluación calculada de ${referenciaBeca(seleccionado)}.`}
        </p>
      </Modal>

      {/* Modal aplicar consecuencia (con OTP si REVOCACION) */}
      <Modal
        open={modalConsecuencia}
        onClose={() => { if (!aplicandoConsecuencia && !solicitandoOtpRev) setModalConsecuencia(false); }}
        title="Aplicar consecuencia de permanencia"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalConsecuencia(false)}
              disabled={aplicandoConsecuencia || solicitandoOtpRev}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void manejarAplicarConsecuencia()}
              disabled={
                aplicandoConsecuencia ||
                solicitandoOtpRev ||
                (esRevocacionRecomendada && !revisarRevocacion && (!autorizacionOtpRev || !!errorOtpRev))
              }
              className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-50"
            >
              {aplicandoConsecuencia && <Loader2 className="h-4 w-4 animate-spin" />}
              {revisarRevocacion ? "Reanudar revocación autorizada" : "Aplicar consecuencia"}
            </button>
          </>
        }
      >
        <div className="space-y-4">
          {Boolean(errorConsecuenciaHumanizado) && (
            <ProblemAlert
              error={errorConsecuenciaHumanizado}
              onDismiss={() => setErrorConsecuencia(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <p className="text-sm text-[#475569]">
            Se aplicará{" "}
            <strong>
              {etiquetaCodigo(seleccionado?.evaluacion?.consecuenciaRecomendada)}
            </strong>{" "}
            para <strong>{referenciaBeca(seleccionado)}</strong>.
          </p>

          {esRevocacionRecomendada && revisarRevocacion && (
            <p className="rounded-lg border border-[#FDE68A] bg-[#FFFBEB] p-3 text-sm text-[#92400E]">
              No se pudo confirmar el resultado. Puedes reanudar la revocación si el código ya fue
              validado. Se comprobará la autorización anterior sin volver a enviar el código.
            </p>
          )}
          {esRevocacionRecomendada && !revisarRevocacion && (
            <div className="space-y-3 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-4">
              <p className="text-xs font-semibold text-[#991B1B]">
                La revocación definitiva es irreversible y requiere verificación en dos pasos.
              </p>
              <button
                type="button"
                onClick={() => void manejarSolicitarOtpRevocacion()}
                disabled={solicitandoOtpRev || aplicandoConsecuencia}
                className={CLASE_BOTON_SECUNDARIO}
              >
                {solicitandoOtpRev && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                {autorizacionOtpRev ? "Reenviar código" : "Solicitar código"}
              </button>
              <input
                type="password"
                inputMode="numeric"
                maxLength={6}
                value={codigoOtpRev}
                onChange={(event) => setCodigoOtpRev(sanitizarCodigoOtp(event.target.value))}
                disabled={!autorizacionOtpRev || aplicandoConsecuencia || solicitandoOtpRev}
                autoComplete="one-time-code"
                aria-label="Código de verificación de la revocación"
                placeholder="Código de 6 dígitos"
                className={CLASE_CAMPO_BECA}
              />
              {codigoOtpRev && errorOtpRev && (
                <p className="text-xs text-[#991B1B]">{errorOtpRev}</p>
              )}
            </div>
          )}
        </div>
      </Modal>

      {/* Modal registrar reporte académico */}
      <Modal
        open={modalRegistroAbierto}
        onClose={() => { if (!verificandoBeca && !registrandoReporte) setModalRegistroAbierto(false); }}
        title="Registrar reporte académico"
        subtitle="Adjunta la constancia oficial de calificaciones en formato PDF (máx. 5 MB)."
        maxWidthClass="max-w-xl"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalRegistroAbierto(false)}
              disabled={verificandoBeca || registrandoReporte}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-registrar-reporte-equipo"
              disabled={registrandoReporte || (entregaUniversitaria && !regBecaId)}
              className={CLASE_BOTON_PRIMARIO}
            >
              {registrandoReporte && <Loader2 className="h-4 w-4 animate-spin" />}
              Registrar reporte
            </button>
          </>
        }
      >
        <form
          id="form-registrar-reporte-equipo"
          onSubmit={(event) => void manejarRegistrarReporte(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorRegistroHumanizado) && (
            <ProblemAlert
              error={errorRegistroHumanizado}
              onDismiss={() => setErrorRegistro(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {entregaUniversitaria ? (
            <div>
              <label htmlFor="codigo-beca-reporte" className={CLASE_ETIQUETA_BECA}>
                Código de beca <span className="text-[#EF4444]">*</span>
              </label>
              <div className="flex flex-wrap gap-2">
                <input
                  id="codigo-beca-reporte"
                  className={`${CLASE_CAMPO_BECA} min-w-0 flex-1`}
                  value={codigoVisible(codigoBeca) ? codigoBeca : ""}
                  placeholder={codigoBeca.trim() && !codigoVisible(codigoBeca) ? "Código recibido" : "Código de beca"}
                  maxLength={20}
                  disabled={verificandoBeca || registrandoReporte}
                  onChange={(event) => {
                    setCodigoBeca(event.target.value);
                    setRegBecaId("");
                    setErrorRegistro(null);
                  }}
                />
                <button
                  type="button"
                  className={CLASE_BOTON_SECUNDARIO}
                  disabled={verificandoBeca || registrandoReporte || !codigoBeca.trim()}
                  onClick={() => void verificarBeca()}
                >
                  {verificandoBeca ? "Verificando…" : "Verificar beca"}
                </button>
                {codigoBeca.trim() && !codigoVisible(codigoBeca) && (
                  <button type="button" className={CLASE_BOTON_SECUNDARIO}
                    disabled={verificandoBeca || registrandoReporte}
                    onClick={() => { setCodigoBeca(""); setRegBecaId(""); setErrorRegistro(null); }}>
                    Quitar código
                  </button>
                )}
              </div>
              <p className="mt-2 text-sm text-[#475569]" role="status">
                {regBecaId
                  ? "Beca verificada. El reporte se asociará al periodo vigente de tu universidad."
                  : "La verificación confirma la universidad y el periodo de la beca."}
              </p>
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <div>
                <label className={CLASE_ETIQUETA_BECA}>
                  Beca activa <span className="text-[#EF4444]">*</span>
                </label>
                <select
                  value={regBecaId}
                  onChange={(event) => setRegBecaId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Selecciona una beca...</option>
                  {becasParaEntrega.map((b) => (
                    <option key={b.becaId} value={b.becaId}>
                      {referenciaBeca(b)} · {b.nombrePrograma || "Programa"}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA}>
                  Periodo académico <span className="text-[#EF4444]">*</span>
                </label>
                <select
                  value={regPeriodoId}
                  onChange={(event) => setRegPeriodoId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Selecciona un periodo...</option>
                  {periodos.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.codigo} · {p.nombre}
                    </option>
                  ))}
                </select>
              </div>
            </div>
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            {!entregaUniversitaria && (
              <div>
                <label className={CLASE_ETIQUETA_BECA}>
                  Universidad aliada <span className="text-[#EF4444]">*</span>
                </label>
                <select
                  value={regUniversidadId}
                  onChange={(event) => setRegUniversidadId(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="">Selecciona una universidad...</option>
                  {universidades.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.nombre}
                    </option>
                  ))}
                </select>
              </div>
            )}
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Estado de matrícula</label>
              <select
                value={regMatricula}
                onChange={(event) =>
                  setRegMatricula(event.target.value as EstadoMatricula)
                }
                className={CLASE_CAMPO_BECA}
              >
                <option value="MATRICULADO">Matriculado</option>
                <option value="NO_MATRICULADO">No matriculado</option>
                <option value="RETIRADO">Retirado</option>
              </select>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Promedio (0–20) <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                inputMode="decimal"
                value={regPromedio}
                onChange={(event) =>
                  setRegPromedio(sanitizarMontoDecimal(event.target.value))
                }
                onBlur={() => setTocadosReg((prev) => ({ ...prev, promedio: true }))}
                placeholder="17.50"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosReg.promedio && errorRegPromedio && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorRegPromedio}
                </p>
              )}
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias aprobadas</label>
              <input
                type="text"
                inputMode="numeric"
                value={regAprobadas}
                onChange={(event) =>
                  setRegAprobadas(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias reprobadas</label>
              <input
                type="text"
                inputMode="numeric"
                value={regReprobadas}
                onChange={(event) =>
                  setRegReprobadas(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias en curso</label>
              <input
                type="text"
                inputMode="numeric"
                value={regCursando}
                onChange={(event) =>
                  setRegCursando(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Créditos aprobados</label>
              <input
                type="text"
                inputMode="numeric"
                value={regCreditos}
                onChange={(event) =>
                  setRegCreditos(sanitizarEnteroPositivo(event.target.value, 3))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Horas de servicio</label>
              <input
                type="text"
                inputMode="numeric"
                value={regHorasServicio}
                onChange={(event) => {
                  const valor = sanitizarEnteroPositivo(event.target.value, 4);
                  setRegHorasServicio(valor);
                  if (!Number(valor)) setArchivoServicio(null);
                }}
                placeholder="Horas cumplidas"
                className={CLASE_CAMPO_BECA}
              />
              <p className="mt-1 text-xs text-[#475569]">
                Si el programa exige horas, indica el total realizado o 0 si no se cumplió ninguna.
              </p>
            </div>
          </div>

          {Number(regHorasServicio) > 0 && (
            <SelectorPdfBeca
              archivo={archivoServicio}
              onCambiar={setArchivoServicio}
              label="Comprobante de horas de servicio (PDF)"
            />
          )}

          <SelectorPdfBeca
            archivo={regArchivo}
            onCambiar={setRegArchivo}
            label="Constancia de notas (PDF)"
          />
        </form>
      </Modal>
    </div>
  );
}
