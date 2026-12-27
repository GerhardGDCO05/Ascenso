"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { ExternalLink, Loader2, Search } from "lucide-react";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";
import {
  BecaSectionShell,
  crearFiltrosDesdeConfig,
  type BecaKpiValor,
} from "@/components/becas/beca-section-shell";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  AvisoPendienteContrato,
  AvisoRolBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
  SelectorPdfBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFecha,
  formatearFechaHora,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorContratoPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
  validarPdfBeca,
} from "@/lib/api/ms-becas/http";
import {
  aplicarConsecuenciaPermanencia,
  confirmarEvaluacionPermanencia,
  evaluarReporteAcademico,
  obtenerReporteAcademico,
  registrarReporteAcademico,
} from "@/lib/api/ms-becas/reportes-academicos.service";
import {
  consultarCatalogoReportesBecas,
  generarReporteBeca,
} from "@/lib/api/ms-becas/reportes.service";
import type {
  ConsecuenciaPermanencia,
  EstadoMatricula,
  PaginaReportesBecasDto,
  ReporteAcademicoDto,
  ReporteBecaCatalogoDto,
  ReporteGeneradoDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.reportes;

type ModalReportes =
  | "generar"
  | "registrar-academico"
  | "consecuencia"
  | "confirmar"
  | null;

const OPCIONES_TIPO_REPORTE = [
  { value: "BECAS", label: "Becas" },
  { value: "OTORGAMIENTOS", label: "Otorgamientos" },
  { value: "DESEMBOLSOS", label: "Desembolsos" },
  { value: "RENOVACIONES", label: "Renovaciones" },
  { value: "PAUSAS", label: "Pausas" },
];

const OPCIONES_MATRICULA: Array<{ value: EstadoMatricula; label: string }> = [
  { value: "MATRICULADO", label: "Matriculado" },
  { value: "NO_MATRICULADO", label: "No matriculado" },
  { value: "RETIRADO", label: "Retirado" },
];

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function parseNumero(valor: string, etiqueta: string): number {
  const limpio = valor.trim();
  const numero = Number(limpio);
  if (!limpio || !Number.isFinite(numero)) {
    throw new Error(`${etiqueta} debe ser un número válido.`);
  }
  return numero;
}

function parseEnteroNoNegativo(valor: string, etiqueta: string): number {
  const numero = parseNumero(valor, etiqueta);
  if (!Number.isInteger(numero) || numero < 0) {
    throw new Error(`${etiqueta} debe ser un número entero mayor o igual a cero.`);
  }
  return numero;
}

function esHashHex64(valor: string): boolean {
  return /^[0-9a-fA-F]{64}$/.test(valor.trim());
}

function etiquetaConsecuencia(consecuencia?: ConsecuenciaPermanencia | null): string {
  return consecuencia ? etiquetaCodigo(consecuencia) : "—";
}

export function ReportesView() {
  const {
    esBecario,
    esEnlaceUniversidad,
    esCoordinador,
    puedeEntregarReporte,
    puedeGenerarReportes,
    cargandoSesion,
  } = usePermisosBeca();

  // Catálogo planificado de reportes operativos
  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaReportesBecasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  // Reporte operativo generado en la sesión
  const [reporteGenerado, setReporteGenerado] = useState<ReporteGeneradoDto | null>(null);

  // Acciones y modales
  const [modal, setModal] = useState<ModalReportes>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Generar reporte operativo (planificado)
  const [tipoReporte, setTipoReporte] = useState("BECAS");
  const [periodoReporteId, setPeriodoReporteId] = useState("");
  const [programaReporteId, setProgramaReporteId] = useState("");
  const [formatoReporte, setFormatoReporte] = useState<"CSV" | "PDF" | "XLSX">("CSV");

  // Registrar reporte académico
  const [academicoBecaId, setAcademicoBecaId] = useState("");
  const [academicoPeriodoId, setAcademicoPeriodoId] = useState("");
  const [academicoUniversidadId, setAcademicoUniversidadId] = useState("");
  const [promedioPeriodo, setPromedioPeriodo] = useState("");
  const [materiasAprobadas, setMateriasAprobadas] = useState("");
  const [materiasReprobadas, setMateriasReprobadas] = useState("");
  const [materiasCursando, setMateriasCursando] = useState("");
  const [creditosAprobados, setCreditosAprobados] = useState("");
  const [estadoMatricula, setEstadoMatricula] = useState<EstadoMatricula>("MATRICULADO");
  const [horasServicio, setHorasServicio] = useState("");
  const [urlComprobanteServicio, setUrlComprobanteServicio] = useState("");
  const [hashComprobanteServicio, setHashComprobanteServicio] = useState("");
  const [archivoReporte, setArchivoReporte] = useState<File | null>(null);

  // Consulta de reporte académico
  const [becaIdAcademicoInput, setBecaIdAcademicoInput] = useState("");
  const [reporteIdAcademicoInput, setReporteIdAcademicoInput] = useState("");
  const [reporteAcademico, setReporteAcademico] = useState<ReporteAcademicoDto | null>(null);
  const [cargandoReporte, setCargandoReporte] = useState(false);
  const [errorReporte, setErrorReporte] = useState<unknown>(null);
  const [errorValidacionAcademica, setErrorValidacionAcademica] = useState<string | null>(null);
  const [procesandoEvaluacion, setProcesandoEvaluacion] = useState(false);
  const [errorEvaluacionInline, setErrorEvaluacionInline] = useState<unknown>(null);

  // Aplicar consecuencia
  const [codigoOtpConsecuencia, setCodigoOtpConsecuencia] = useState("");
  const [autorizacionOtpConsecuencia, setAutorizacionOtpConsecuencia] = useState("");

  // Confirmar evaluación
  const [confirmarDecision, setConfirmarDecision] = useState(true);
  const [motivoDecisionAcademica, setMotivoDecisionAcademica] = useState("");
  const [siguientePasoBecario, setSiguientePasoBecario] = useState("");

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarCatalogoReportesBecas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar reporte"]),
        tipo: idFiltro(filtrosAplicados["Tipo"]),
        periodoAcademicoId: idFiltro(filtrosAplicados["Periodo académico"]),
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(errorVisibleBeca(err));
    } finally {
      setCargandoLista(false);
    }
  }, [pagina, filtrosAplicados]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  async function cargarReporteAcademico(idBeca: string, idReporte: string) {
    const becaId = idBeca.trim();
    const reporteId = idReporte.trim();
    if (!esGuidValido(becaId)) {
      setErrorValidacionAcademica("Ingresa un identificador de beca válido (UUID).");
      return;
    }
    if (!esGuidValido(reporteId)) {
      setErrorValidacionAcademica("Ingresa un identificador de reporte académico válido (UUID).");
      return;
    }

    setCargandoReporte(true);
    setErrorValidacionAcademica(null);
    setErrorReporte(null);
    setErrorEvaluacionInline(null);
    try {
      const data = await obtenerReporteAcademico(becaId, reporteId);
      setReporteAcademico(data);
      setBecaIdAcademicoInput(data.becaId);
      setReporteIdAcademicoInput(data.id);
    } catch (err) {
      setReporteAcademico(null);
      setErrorReporte(errorVisibleBeca(err));
    } finally {
      setCargandoReporte(false);
    }
  }

  async function refrescarReporteAcademico(becaId: string, reporteId: string) {
    try {
      const data = await obtenerReporteAcademico(becaId, reporteId);
      setReporteAcademico(data);
    } catch {
      // Se conserva la evaluación devuelta por la operación exitosa.
    }
  }

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const reportes = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Catálogo de reportes" },
        { value: "—", footer: "Resumen de cartera" },
        { value: "—", footer: "Resumen financiero" },
        { value: "—", footer: "Archivos generados" },
      ];
    }

    const becas = reportes.filter((r) => r.tipo === "BECAS").length;
    const desembolsos = reportes.filter((r) => r.tipo === "DESEMBOLSOS").length;
    const exportaciones = reportes.filter((r) => Boolean(r.ultimaGeneracion)).length;

    return [
      { value: String(reportes.length), footer: "Reportes en la página visible" },
      { value: String(becas), footer: "Resumen de cartera" },
      { value: String(desembolsos), footer: "Resumen financiero" },
      { value: String(exportaciones), footer: "Con generación registrada" },
    ];
  }, [datos, reportes]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirGenerar(tipo = "BECAS", periodo = "") {
    setModal("generar");
    setErrorAccion(null);
    setTipoReporte(tipo);
    setPeriodoReporteId(periodo);
    setProgramaReporteId("");
    setFormatoReporte("CSV");
  }

  function abrirRegistrarAcademico() {
    setModal("registrar-academico");
    setErrorAccion(null);
    setAcademicoBecaId(becaIdAcademicoInput.trim());
    setAcademicoPeriodoId("");
    setAcademicoUniversidadId("");
    setPromedioPeriodo("");
    setMateriasAprobadas("");
    setMateriasReprobadas("");
    setMateriasCursando("");
    setCreditosAprobados("");
    setEstadoMatricula("MATRICULADO");
    setHorasServicio("");
    setUrlComprobanteServicio("");
    setHashComprobanteServicio("");
    setArchivoReporte(null);
  }

  function abrirConsecuencia() {
    setModal("consecuencia");
    setErrorAccion(null);
    setCodigoOtpConsecuencia("");
    setAutorizacionOtpConsecuencia("");
  }

  function abrirConfirmar() {
    setModal("confirmar");
    setErrorAccion(null);
    setConfirmarDecision(true);
    setMotivoDecisionAcademica("");
    setSiguientePasoBecario("");
  }

  async function manejarEvaluacionInline() {
    if (!reporteAcademico) return;
    setProcesandoEvaluacion(true);
    setErrorEvaluacionInline(null);
    setMensajeExito(null);
    const { becaId, id: reporteId } = reporteAcademico;
    try {
      const evaluacion = await evaluarReporteAcademico(becaId, reporteId);
      setReporteAcademico((prev) => (prev ? { ...prev, evaluacion } : prev));
      setMensajeExito(
        `Evaluación de permanencia registrada. ${
          evaluacion.cumpleCondiciones ? "Cumple las condiciones." : "No cumple las condiciones."
        }${
          evaluacion.consecuenciaRecomendada
            ? ` Consecuencia recomendada: ${etiquetaConsecuencia(evaluacion.consecuenciaRecomendada)}.`
            : ""
        }`,
      );
      await refrescarReporteAcademico(becaId, reporteId);
    } catch (err) {
      setErrorEvaluacionInline(errorVisibleBeca(err));
    } finally {
      setProcesandoEvaluacion(false);
    }
  }

  async function manejarAccion(event: FormEvent) {
    event.preventDefault();
    if (!modal) return;

    setErrorAccion(null);
    setProcesando(true);
    try {
      if (modal === "generar") {
        const periodo = periodoReporteId.trim();
        const programa = programaReporteId.trim();
        if (periodo && !esGuidValido(periodo)) {
          throw new Error("El identificador de periodo académico debe ser un UUID válido.");
        }
        if (programa && !esGuidValido(programa)) {
          throw new Error("El identificador de programa debe ser un UUID válido.");
        }
        if (!tipoReporte.trim()) {
          throw new Error("Selecciona el tipo de reporte.");
        }

        const resultado = await generarReporteBeca({
          tipo: tipoReporte,
          periodoAcademicoId: periodo || null,
          programaBecaId: programa || null,
          formato: formatoReporte,
        });
        setReporteGenerado(resultado);
        setMensajeExito(
          `Reporte "${textoVisibleBeca(resultado.nombre) ?? resultado.nombre}" registrado. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setModal(null);
        if (!consultaPendiente) {
          void cargarLista();
        }
      } else if (modal === "registrar-academico") {
        const becaId = academicoBecaId.trim();
        const periodoId = academicoPeriodoId.trim();
        const universidadId = academicoUniversidadId.trim();

        if (!esGuidValido(becaId)) {
          throw new Error("Ingresa un identificador de beca válido (UUID).");
        }
        if (!esGuidValido(periodoId)) {
          throw new Error("Ingresa un identificador de periodo académico válido (UUID).");
        }
        if (!esGuidValido(universidadId)) {
          throw new Error("Ingresa un identificador de universidad aliada válido (UUID).");
        }

        const promedio = parseNumero(promedioPeriodo, "El promedio del periodo");
        if (promedio < 0 || promedio > 20) {
          throw new Error("El promedio del periodo debe estar entre 0 y 20.");
        }
        if (Math.round(promedio * 100) / 100 !== promedio) {
          throw new Error("El promedio del periodo admite como máximo dos decimales.");
        }
        const aprobadas = parseEnteroNoNegativo(materiasAprobadas, "Las materias aprobadas");
        const reprobadas = parseEnteroNoNegativo(materiasReprobadas, "Las materias reprobadas");
        const cursando = parseEnteroNoNegativo(materiasCursando, "Las materias en curso");
        const creditos = parseEnteroNoNegativo(creditosAprobados, "Los créditos aprobados");

        if (creditos > 0 && aprobadas === 0) {
          throw new Error(
            "No se pueden informar créditos aprobados sin materias aprobadas.",
          );
        }
        if (estadoMatricula !== "MATRICULADO" && cursando > 0) {
          throw new Error(
            "Solo un estudiante matriculado puede tener materias en curso.",
          );
        }

        const horas = horasServicio.trim()
          ? parseEnteroNoNegativo(horasServicio, "Las horas de servicio cumplidas")
          : null;
        const urlServicio = urlComprobanteServicio.trim();
        const hashServicio = hashComprobanteServicio.trim();
        if (hashServicio && !esHashHex64(hashServicio)) {
          throw new Error(
            "La huella del comprobante de servicio debe ser SHA-256 hexadecimal de 64 caracteres.",
          );
        }
        if ((horas ?? 0) > 0 && (!urlServicio || !hashServicio)) {
          throw new Error(
            "Si informas horas de servicio cumplidas debes adjuntar la URL y la huella SHA-256 del comprobante.",
          );
        }

        if (!archivoReporte) {
          throw new Error("Selecciona el comprobante de notas en PDF.");
        }
        const errorPdf = await validarPdfBeca(archivoReporte);
        if (errorPdf) {
          throw new Error(errorPdf);
        }

        const resultado = await registrarReporteAcademico(becaId, {
          periodoAcademicoId: periodoId,
          promedioPeriodo: promedio,
          materiasAprobadas: aprobadas,
          materiasReprobadas: reprobadas,
          materiasCursando: cursando,
          creditosAprobados: creditos,
          estadoMatricula,
          universidadAliadaId: universidadId,
          archivo: archivoReporte,
          horasServicioCumplidas: horas,
          urlComprobanteServicio: urlServicio || null,
          hashComprobanteServicioSha256: hashServicio || null,
        });
        setMensajeExito(
          `Reporte académico registrado. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setModal(null);
        setBecaIdAcademicoInput(becaId);
        setReporteIdAcademicoInput(resultado.id);
        setReporteAcademico(resultado);
        await refrescarReporteAcademico(becaId, resultado.id);
      } else if (modal === "consecuencia") {
        if (!reporteAcademico) {
          throw new Error("Consulta primero un reporte académico.");
        }
        const evaluacion = reporteAcademico.evaluacion;
        if (!evaluacion) {
          throw new Error("El reporte académico aún no tiene evaluación de permanencia.");
        }
        const codigoOtp = codigoOtpConsecuencia.trim();
        const autorizacionOtpId = autorizacionOtpConsecuencia.trim();
        if (autorizacionOtpId && !esGuidValido(autorizacionOtpId)) {
          throw new Error("El identificador de autorización OTP debe ser un UUID válido.");
        }
        if (evaluacion.consecuenciaRecomendada === "REVOCACION") {
          if (!codigoOtp) {
            throw new Error("La revocación académica requiere el código OTP.");
          }
          if (!autorizacionOtpId) {
            throw new Error(
              "La revocación académica requiere el identificador de autorización OTP.",
            );
          }
        }

        const actualizada = await aplicarConsecuenciaPermanencia(
          reporteAcademico.becaId,
          reporteAcademico.id,
          { codigoOtp: codigoOtp || null },
          { autorizacionOtpId: autorizacionOtpId || undefined },
        );
        setReporteAcademico((prev) => (prev ? { ...prev, evaluacion: actualizada } : prev));
        setMensajeExito(
          `Consecuencia aplicada: ${etiquetaConsecuencia(actualizada.consecuenciaAplicada)}.`,
        );
        setModal(null);
        await refrescarReporteAcademico(reporteAcademico.becaId, reporteAcademico.id);
      } else if (modal === "confirmar") {
        if (!reporteAcademico) {
          throw new Error("Consulta primero un reporte académico.");
        }
        if (!reporteAcademico.evaluacion) {
          throw new Error("El reporte académico aún no tiene evaluación de permanencia.");
        }
        const motivo = motivoDecisionAcademica.trim();
        const siguientePaso = siguientePasoBecario.trim();
        if (!motivo) {
          throw new Error("El motivo de la decisión es obligatorio.");
        }
        if (motivo.length > 1000) {
          throw new Error("El motivo de la decisión no puede superar 1000 caracteres.");
        }
        if (!siguientePaso) {
          throw new Error("El siguiente paso del becario es obligatorio.");
        }
        if (siguientePaso.length > 1000) {
          throw new Error("El siguiente paso del becario no puede superar 1000 caracteres.");
        }

        const actualizada = await confirmarEvaluacionPermanencia(
          reporteAcademico.becaId,
          reporteAcademico.id,
          {
            confirmar: confirmarDecision,
            motivoDecision: motivo,
            siguientePasoBecario: siguientePaso,
          },
        );
        setReporteAcademico((prev) => (prev ? { ...prev, evaluacion: actualizada } : prev));
        setMensajeExito(
          `Evaluación confirmada. Estado de la consecuencia: ${etiquetaCodigo(actualizada.estadoConfirmacion)}.`,
        );
        setModal(null);
        await refrescarReporteAcademico(reporteAcademico.becaId, reporteAcademico.id);
      }
    } catch (err) {
      setErrorAccion(errorVisibleBeca(err));
    } finally {
      setProcesando(false);
    }
  }

  const evaluacion = reporteAcademico?.evaluacion ?? null;
  const esRevocacionRecomendada = evaluacion?.consecuenciaRecomendada === "REVOCACION";

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar el catálogo de reportes"
            : "Catálogo de reportes pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. El seguimiento académico y las operaciones por beca seguirán disponibles cuando el servicio responda."
            : "El servicio aún no expone el catálogo operativo de reportes. Mientras tanto, puedes consultar reportes académicos por beca y registrar entregas."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  const avisoErrorAccion =
    errorAccion && esErrorContratoPendiente(errorAccion) ? (
      <AvisoPendienteContrato
        titulo="Operación pendiente de contrato"
        descripcion="La operación solicitada aún no está publicada por el servicio de becas. No se registró ningún dato."
      />
    ) : errorAccion && esErrorServicioNoDisponible(errorAccion) ? (
      <AvisoPendienteContrato
        titulo="No se pudo conectar con el servicio de becas"
        descripcion="El servicio no respondió o no está disponible en este momento. Intenta nuevamente cuando el servicio esté operativo."
      />
    ) : Boolean(errorAccion) ? (
      <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
    ) : null;

  return (
    <>
      <BecaSectionShell
        config={config}
        kpis={kpis}
        estado={
          cargandoLista
            ? { label: "Consultando reportes...", variant: "neutral" }
            : datos
              ? { label: "Catálogo conectado", variant: "success" }
              : consultaPendiente
                ? { label: "Catálogo pendiente", variant: "warning" }
                : errorLista
                  ? { label: "Error de consulta", variant: "danger" }
                  : { label: config.status, variant: config.statusVariant }
        }
        filtros={crearFiltrosDesdeConfig(config, filtros, (label, valor) =>
          setFiltros((prev) => ({ ...prev, [label]: valor })),
        )}
        onAplicarFiltros={manejarAplicarFiltros}
        aplicandoFiltros={cargandoLista}
        onAccionPrimaria={puedeGenerarReportes ? () => abrirGenerar() : undefined}
        accionesExtra={
          puedeEntregarReporte
            ? [
                {
                  label: "Registrar reporte académico",
                  onClick: abrirRegistrarAcademico,
                  title: "Registrar la entrega académica de una beca",
                },
              ]
            : []
        }
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !esBecario && !esEnlaceUniversidad && !esCoordinador && (
              <AvisoRolBeca mensaje="La entrega de reportes académicos requiere rol de becario o enlace de universidad; la consulta y evaluación requieren rol de becario propietario o coordinación con alcance." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={reportes.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && reportes.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "reportes",
              }
            : undefined
        }
        descripcionTabla="Catálogo operativo de reportes y seguimiento académico"
        despuesTabla={
          <div className="space-y-6">
            {reporteGenerado && (
              <section className="rounded-xl border border-[#BBF7D0] bg-white p-6 shadow-xs">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Último reporte generado en esta sesión
                    </p>
                    <h2 className="mt-1 font-display text-lg font-semibold text-[#0F172A]">
                      {textoVisibleBeca(reporteGenerado.nombre) ?? reporteGenerado.nombre}
                    </h2>
                  </div>
                  <Badge variant={varianteEstado(reporteGenerado.estado)} dot>
                    {etiquetaCodigo(reporteGenerado.estado)}
                  </Badge>
                </div>
                <div className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  <DatoResumenBeca label="Tipo">
                    {etiquetaCodigo(reporteGenerado.tipo)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Fecha de generación">
                    {formatearFechaHora(reporteGenerado.fechaGeneracion)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Registros">
                    {reporteGenerado.registros}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Identificador">
                    <span className="font-mono text-[11px]">
                      {truncarGuid(reporteGenerado.id)}
                    </span>
                  </DatoResumenBeca>
                </div>
                {reporteGenerado.urlDescarga && (
                  <a
                    href={reporteGenerado.urlDescarga}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="mt-4 inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
                  >
                    <ExternalLink className="h-3.5 w-3.5" />
                    Descargar reporte
                  </a>
                )}
              </section>
            )}

            <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
              <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
                <div>
                  <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                    Seguimiento académico por beca
                  </h2>
                  <p className="mt-0.5 text-xs text-[#64748B]">
                    Consulta un reporte académico por beca, revisa la evaluación de permanencia y
                    registra las decisiones de coordinación.
                  </p>
                </div>
                <Badge variant="neutral">Consulta directa</Badge>
              </div>

              <form
                onSubmit={(event) => {
                  event.preventDefault();
                  void cargarReporteAcademico(becaIdAcademicoInput, reporteIdAcademicoInput);
                }}
                className="mt-4 grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-start"
              >
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-beca-id">
                    Identificador de la beca
                  </label>
                  <input
                    id="academico-beca-id"
                    type="text"
                    value={becaIdAcademicoInput}
                    onChange={(event) => setBecaIdAcademicoInput(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reporte-id">
                    Identificador del reporte
                  </label>
                  <input
                    id="academico-reporte-id"
                    type="text"
                    value={reporteIdAcademicoInput}
                    onChange={(event) => setReporteIdAcademicoInput(event.target.value)}
                    placeholder="UUID del reporte académico"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                  />
                </div>
                <button
                  type="submit"
                  disabled={cargandoReporte}
                  className={`${CLASE_BOTON_PRIMARIO} sm:mt-5`}
                >
                  {cargandoReporte ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <Search className="h-4 w-4" />
                  )}
                  Consultar reporte
                </button>
              </form>
              {errorValidacionAcademica && (
                <p className="mt-2 text-xs font-medium text-[#DC2626]">
                  {errorValidacionAcademica}
                </p>
              )}

              {Boolean(errorReporte) && (
                <ProblemAlert
                  error={errorReporte}
                  onDismiss={() => setErrorReporte(null)}
                  className="mt-4"
                />
              )}

              {Boolean(errorEvaluacionInline) && (
                <ProblemAlert
                  error={errorEvaluacionInline}
                  onDismiss={() => setErrorEvaluacionInline(null)}
                  className="mt-4"
                />
              )}

              {cargandoReporte && (
                <div className="mt-4 flex items-center gap-2 text-xs text-[#64748B]">
                  <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
                  Consultando reporte académico...
                </div>
              )}

              {reporteAcademico && !cargandoReporte && (
                <div className="mt-5 space-y-5 border-t border-[#F1F5F9] pt-5">
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <h3 className="text-base font-bold text-[#0F172A]">
                          Reporte académico
                        </h3>
                        <Badge variant={varianteEstado(reporteAcademico.estado)} dot>
                          {etiquetaCodigo(reporteAcademico.estado)}
                        </Badge>
                        {reporteAcademico.entregaTardia && (
                          <Badge variant="warning">Entrega tardía</Badge>
                        )}
                      </div>
                      <p className="mt-1 font-mono text-[11px] text-[#64748B]">
                        {reporteAcademico.id}
                      </p>
                    </div>
                    {reporteAcademico.urlComprobanteNotasFirebase && (
                      <a
                        href={reporteAcademico.urlComprobanteNotasFirebase}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
                      >
                        <ExternalLink className="h-3.5 w-3.5" />
                        Ver comprobante de notas
                      </a>
                    )}
                  </div>

                  <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                    <DatoResumenBeca label="Beca">
                      <span className="font-mono text-[11px]">
                        {truncarGuid(reporteAcademico.becaId)}
                      </span>
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Periodo académico">
                      <span className="font-mono text-[11px]">
                        {truncarGuid(reporteAcademico.periodoAcademicoId)}
                      </span>
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Universidad aliada">
                      <span className="font-mono text-[11px]">
                        {truncarGuid(reporteAcademico.universidadAliadaId)}
                      </span>
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Fuente de entrega">
                      {etiquetaCodigo(reporteAcademico.fuenteEntrega)}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Promedio del periodo">
                      {reporteAcademico.promedioPeriodo}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Estado de matrícula">
                      {etiquetaCodigo(reporteAcademico.estadoMatricula)}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Materias aprobadas / reprobadas">
                      {reporteAcademico.materiasAprobadas} / {reporteAcademico.materiasReprobadas}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Materias en curso">
                      {reporteAcademico.materiasCursando}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Créditos aprobados">
                      {reporteAcademico.creditosAprobados}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Horas de servicio cumplidas">
                      {reporteAcademico.horasServicioCumplidas ?? "—"}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Fecha de entrega">
                      {formatearFechaHora(reporteAcademico.fechaEntrega)}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Límite del periodo">
                      {formatearFecha(reporteAcademico.fechaLimitePeriodo)}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Revisado por">
                      <span className="font-mono text-[11px]">
                        {truncarGuid(reporteAcademico.revisadoPorUsuarioId)}
                      </span>
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Fecha de revisión">
                      {formatearFechaHora(reporteAcademico.fechaRevision)}
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Tamaño del comprobante">
                      {reporteAcademico.tamanioComprobanteBytes.toLocaleString("es-ES")} bytes
                    </DatoResumenBeca>
                    <DatoResumenBeca label="Huella SHA-256">
                      <span className="break-all font-mono text-[10px]">
                        {reporteAcademico.hashComprobanteSha256}
                      </span>
                    </DatoResumenBeca>
                  </div>

                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                          Evaluación de permanencia
                        </p>
                        <p className="mt-1 text-xs text-[#64748B]">
                          {evaluacion
                            ? `Evaluada el ${formatearFechaHora(evaluacion.fechaEvaluacion)}.`
                            : "El reporte aún no tiene evaluación de permanencia."}
                        </p>
                      </div>
                      {evaluacion && (
                        <div className="flex flex-wrap items-center gap-2">
                          <Badge
                            variant={evaluacion.cumpleCondiciones ? "success" : "danger"}
                            dot
                          >
                            {evaluacion.cumpleCondiciones
                              ? "Cumple condiciones"
                              : "No cumple condiciones"}
                          </Badge>
                          <Badge variant={varianteEstado(evaluacion.estadoConfirmacion)}>
                            {etiquetaCodigo(evaluacion.estadoConfirmacion)}
                          </Badge>
                        </div>
                      )}
                    </div>

                    {evaluacion ? (
                      <div className="mt-4 space-y-4">
                        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                          <DatoResumenBeca label="Consecuencia recomendada">
                            {etiquetaConsecuencia(evaluacion.consecuenciaRecomendada)}
                          </DatoResumenBeca>
                          <DatoResumenBeca label="Consecuencia aplicada">
                            {etiquetaConsecuencia(evaluacion.consecuenciaAplicada)}
                          </DatoResumenBeca>
                          <DatoResumenBeca label="Estado de confirmación">
                            {etiquetaCodigo(evaluacion.estadoConfirmacion)}
                          </DatoResumenBeca>
                          <DatoResumenBeca label="Evaluada por">
                            <span className="font-mono text-[11px]">
                              {truncarGuid(evaluacion.evaluadoPorCoordinadorId)}
                            </span>
                          </DatoResumenBeca>
                        </div>

                        {(evaluacion.motivoDecision || evaluacion.siguientePasoBecario) && (
                          <div className="grid gap-3 sm:grid-cols-2">
                            {evaluacion.motivoDecision && (
                              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3.5 text-xs">
                                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                                  Motivo de la decisión
                                </p>
                                <p className="mt-1 leading-relaxed text-[#0F172A]">
                                  {textoVisibleBeca(evaluacion.motivoDecision)}
                                </p>
                              </div>
                            )}
                            {evaluacion.siguientePasoBecario && (
                              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3.5 text-xs">
                                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                                  Siguiente paso del becario
                                </p>
                                <p className="mt-1 leading-relaxed text-[#0F172A]">
                                  {textoVisibleBeca(evaluacion.siguientePasoBecario)}
                                </p>
                              </div>
                            )}
                          </div>
                        )}

                        {evaluacion.detalleCondiciones.length > 0 && (
                          <div className="overflow-x-auto rounded-lg border border-[#E2E8F0] bg-white">
                            <table className="min-w-full text-left text-xs">
                              <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                                <tr>
                                  <th className="px-3 py-2.5 font-bold">Condición</th>
                                  <th className="px-3 py-2.5 font-bold">Requerido</th>
                                  <th className="px-3 py-2.5 font-bold">Obtenido</th>
                                  <th className="px-3 py-2.5 font-bold">Resultado</th>
                                </tr>
                              </thead>
                              <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                                {evaluacion.detalleCondiciones.map((detalle, indice) => (
                                  <tr key={`${detalle.condicion}-${indice}`}>
                                    <td className="px-3 py-2.5 font-medium text-[#0F172A]">
                                      {etiquetaCodigo(detalle.condicion)}
                                    </td>
                                    <td className="px-3 py-2.5">{detalle.valorRequerido}</td>
                                    <td className="px-3 py-2.5">{detalle.valorObtenido}</td>
                                    <td className="px-3 py-2.5">
                                      <Badge variant={detalle.cumple ? "success" : "danger"} dot>
                                        {detalle.cumple ? "Cumple" : "No cumple"}
                                      </Badge>
                                    </td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </div>
                        )}
                      </div>
                    ) : (
                      <p className="mt-3 text-xs text-[#64748B]">
                        {esCoordinador
                          ? "Puedes evaluar la permanencia del becario con base en este reporte."
                          : "La evaluación de permanencia la realiza coordinación de programa."}
                      </p>
                    )}

                    {esCoordinador && (
                      <div className="mt-4 flex flex-wrap items-center gap-2 border-t border-[#E2E8F0] pt-4">
                        {!evaluacion && (
                          <button
                            type="button"
                            onClick={() => void manejarEvaluacionInline()}
                            disabled={procesandoEvaluacion}
                            className={CLASE_BOTON_PRIMARIO}
                          >
                            {procesandoEvaluacion && (
                              <Loader2 className="h-4 w-4 animate-spin" />
                            )}
                            Evaluar permanencia
                          </button>
                        )}
                        {evaluacion?.estadoConfirmacion === "PENDIENTE_CONFIRMACION" && (
                          <button
                            type="button"
                            onClick={abrirConfirmar}
                            className={CLASE_BOTON_PRIMARIO}
                          >
                            Confirmar evaluación
                          </button>
                        )}
                        {evaluacion?.estadoConfirmacion === "CONFIRMADA" &&
                          evaluacion.consecuenciaAplicada === null && (
                            <button
                              type="button"
                              onClick={abrirConsecuencia}
                              className={CLASE_BOTON_PRIMARIO}
                            >
                              Aplicar consecuencia
                            </button>
                          )}
                        {!evaluacion && (
                          <span className="text-[11px] text-[#64748B]">
                            La evaluación requiere coordinación con alcance y segundo factor activo.
                          </span>
                        )}
                      </div>
                    )}
                  </div>
                </div>
              )}

              {!reporteAcademico && !cargandoReporte && (
                <p className="mt-4 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                  Ingresa los identificadores de la beca y del reporte académico para consultar su
                  detalle y evaluación de permanencia.
                </p>
              )}
            </section>

          </div>
        }
      >
        {reportes.map((item: ReporteBecaCatalogoDto) => (
          <tr key={item.id} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-semibold text-[#0F172A]">
                {textoVisibleBeca(item.nombre) ?? item.nombre}
              </div>
              <div className="mt-0.5 text-[11px] text-[#64748B]">
                {etiquetaCodigo(item.tipo)}
                {item.descripcion ? ` · ${textoVisibleBeca(item.descripcion)}` : ""}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
              {item.periodoAcademicoId ? truncarGuid(item.periodoAcademicoId) : "—"}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {formatearFechaHora(item.ultimaGeneracion)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {item.registros ?? "—"}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {item.estado ? (
                <Badge variant={varianteEstado(item.estado)} dot>
                  {etiquetaCodigo(item.estado)}
                </Badge>
              ) : (
                <span className="text-[#94A3B8]">—</span>
              )}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <button
                type="button"
                onClick={() =>
                  abrirGenerar(item.tipo, item.periodoAcademicoId ?? "")
                }
                className={CLASE_BOTON_SECUNDARIO}
              >
                Generar
              </button>
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={modal !== null}
        onClose={() => {
          if (!procesando) setModal(null);
        }}
        title={
          modal === "generar"
            ? "Generar reporte de becas"
            : modal === "registrar-academico"
              ? "Registrar reporte académico"
              : modal === "consecuencia"
                ? "Aplicar consecuencia de permanencia"
                : "Confirmar evaluación de permanencia"
        }
        subtitle={
          modal === "generar"
            ? "Catálogo operativo de reportes"
            : modal === "registrar-academico"
              ? "Entrega del comprobante de notas del periodo"
              : "Decisión de coordinación con segundo factor activo"
        }
        eyebrow="Reportes y seguimiento académico"
        maxWidthClass={modal === "registrar-academico" ? "max-w-3xl" : "max-w-xl"}
        footer={
          <>
            <button
              type="button"
              onClick={() => setModal(null)}
              disabled={procesando}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-accion-reportes"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              {modal === "generar"
                ? "Generar reporte"
                : modal === "registrar-academico"
                  ? "Registrar reporte"
                  : modal === "consecuencia"
                    ? "Aplicar consecuencia"
                    : "Confirmar evaluación"}
            </button>
          </>
        }
      >
        <form
          id="form-accion-reportes"
          onSubmit={(event) => void manejarAccion(event)}
          className="space-y-4"
        >
          {avisoErrorAccion}

          {modal === "generar" && (
            <>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="reporte-tipo">
                    Tipo de reporte
                  </label>
                  <select
                    id="reporte-tipo"
                    value={tipoReporte}
                    onChange={(event) => setTipoReporte(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                  >
                    {OPCIONES_TIPO_REPORTE.map((opcion) => (
                      <option key={opcion.value} value={opcion.value}>
                        {opcion.label}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="reporte-formato">
                    Formato
                  </label>
                  <select
                    id="reporte-formato"
                    value={formatoReporte}
                    onChange={(event) =>
                      setFormatoReporte(event.target.value as "CSV" | "PDF" | "XLSX")
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="CSV">CSV</option>
                    <option value="PDF">PDF</option>
                    <option value="XLSX">XLSX</option>
                  </select>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reporte-periodo">
                  Periodo académico (opcional)
                </label>
                <input
                  id="reporte-periodo"
                  type="text"
                  value={periodoReporteId}
                  onChange={(event) => setPeriodoReporteId(event.target.value)}
                  placeholder="UUID del periodo académico"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reporte-programa">
                  Programa (opcional)
                </label>
                <input
                  id="reporte-programa"
                  type="text"
                  value={programaReporteId}
                  onChange={(event) => setProgramaReporteId(event.target.value)}
                  placeholder="UUID del programa de beca"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La generación de reportes operativos depende del contrato del catálogo. Si el
                servicio aún no lo publica, se informará el estado pendiente sin datos simulados.
              </p>
            </>
          )}

          {modal === "registrar-academico" && (
            <>
              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-beca">
                    Beca <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-beca"
                    type="text"
                    value={academicoBecaId}
                    onChange={(event) => setAcademicoBecaId(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-periodo">
                    Periodo académico <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-periodo"
                    type="text"
                    value={academicoPeriodoId}
                    onChange={(event) => setAcademicoPeriodoId(event.target.value)}
                    placeholder="UUID del periodo"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-universidad">
                    Universidad aliada <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-universidad"
                    type="text"
                    value={academicoUniversidadId}
                    onChange={(event) => setAcademicoUniversidadId(event.target.value)}
                    placeholder="UUID de la universidad"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-promedio">
                    Promedio del periodo <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-promedio"
                    type="number"
                    min={0}
                    max={20}
                    step="0.01"
                    value={promedioPeriodo}
                    onChange={(event) => setPromedioPeriodo(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-matricula">
                    Estado de matrícula
                  </label>
                  <select
                    id="academico-reg-matricula"
                    value={estadoMatricula}
                    onChange={(event) =>
                      setEstadoMatricula(event.target.value as EstadoMatricula)
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    {OPCIONES_MATRICULA.map((opcion) => (
                      <option key={opcion.value} value={opcion.value}>
                        {opcion.label}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-creditos">
                    Créditos aprobados <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-creditos"
                    type="number"
                    min={0}
                    step={1}
                    value={creditosAprobados}
                    onChange={(event) => setCreditosAprobados(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-aprobadas">
                    Materias aprobadas <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-aprobadas"
                    type="number"
                    min={0}
                    step={1}
                    value={materiasAprobadas}
                    onChange={(event) => setMateriasAprobadas(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-reprobadas">
                    Materias reprobadas <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-reprobadas"
                    type="number"
                    min={0}
                    step={1}
                    value={materiasReprobadas}
                    onChange={(event) => setMateriasReprobadas(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-cursando">
                    Materias en curso <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="academico-reg-cursando"
                    type="number"
                    min={0}
                    step={1}
                    value={materiasCursando}
                    disabled={estadoMatricula !== "MATRICULADO"}
                    onChange={(event) => setMateriasCursando(event.target.value)}
                    className={`${CLASE_CAMPO_BECA} disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]`}
                    required={estadoMatricula === "MATRICULADO"}
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-horas">
                    Horas de servicio cumplidas
                  </label>
                  <input
                    id="academico-reg-horas"
                    type="number"
                    min={0}
                    step={1}
                    value={horasServicio}
                    onChange={(event) => setHorasServicio(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-url-servicio">
                    URL del comprobante de servicio
                  </label>
                  <input
                    id="academico-reg-url-servicio"
                    type="url"
                    value={urlComprobanteServicio}
                    onChange={(event) => setUrlComprobanteServicio(event.target.value)}
                    placeholder="https://..."
                    className={CLASE_CAMPO_BECA}
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="academico-reg-hash-servicio">
                    Huella SHA-256 del comprobante de servicio
                  </label>
                  <input
                    id="academico-reg-hash-servicio"
                    type="text"
                    value={hashComprobanteServicio}
                    onChange={(event) => setHashComprobanteServicio(event.target.value)}
                    placeholder="64 caracteres hexadecimales"
                    className={`${CLASE_CAMPO_BECA} font-mono text-[11px]`}
                  />
                </div>
              </div>

              <SelectorPdfBeca
                archivo={archivoReporte}
                onCambiar={setArchivoReporte}
                label="Comprobante de notas en PDF"
                helperText="PDF de hasta 5 MB; el servicio valida la firma y el hash SHA-256 calculado."
              />
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La fuente de entrega se determina por el rol autenticado: becario propietario o
                enlace de universidad autorizado. Los campos numéricos deben ser coherentes con la
                matrícula y el rendimiento reportados.
              </p>
            </>
          )}

          {modal === "consecuencia" && (
            <>
              <div className="rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
                Consecuencia recomendada:{" "}
                <strong>{etiquetaConsecuencia(evaluacion?.consecuenciaRecomendada)}</strong>. La
                operación solo procede si la evaluación fue confirmada y la consecuencia aún no se
                aplicó.
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reportes-otp-consecuencia">
                  Código OTP {esRevocacionRecomendada && <span className="text-[#EF4444]">*</span>}
                </label>
                <input
                  id="reportes-otp-consecuencia"
                  type="text"
                  value={codigoOtpConsecuencia}
                  onChange={(event) => setCodigoOtpConsecuencia(event.target.value)}
                  placeholder="Obligatorio para revocación académica"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required={esRevocacionRecomendada}
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reportes-autorizacion-consecuencia">
                  Autorización OTP{" "}
                  {esRevocacionRecomendada && <span className="text-[#EF4444]">*</span>}
                </label>
                <input
                  id="reportes-autorizacion-consecuencia"
                  type="text"
                  value={autorizacionOtpConsecuencia}
                  onChange={(event) => setAutorizacionOtpConsecuencia(event.target.value)}
                  placeholder="UUID de autorización OTP"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required={esRevocacionRecomendada}
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                Las consecuencias de suspensión o revocación dependen de la disponibilidad de los
                contratos de presupuesto y movimientos financieros. Si la operación no está
                habilitada, el servicio informará el motivo sin aplicar cambios.
              </p>
            </>
          )}

          {modal === "confirmar" && (
            <>
              <div>
                <span className={CLASE_ETIQUETA_BECA}>Decisión</span>
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => setConfirmarDecision(true)}
                    className={
                      confirmarDecision
                        ? "rounded-lg bg-[#16A34A] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Confirmar consecuencia
                  </button>
                  <button
                    type="button"
                    onClick={() => setConfirmarDecision(false)}
                    className={
                      !confirmarDecision
                        ? "rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Rechazar
                  </button>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reportes-motivo-decision">
                  Motivo de la decisión <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="reportes-motivo-decision"
                  value={motivoDecisionAcademica}
                  onChange={(event) => setMotivoDecisionAcademica(event.target.value)}
                  maxLength={1000}
                  placeholder="Sustenta la decisión sobre la permanencia (máximo 1000 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="reportes-siguiente-paso">
                  Siguiente paso del becario <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="reportes-siguiente-paso"
                  value={siguientePasoBecario}
                  onChange={(event) => setSiguientePasoBecario(event.target.value)}
                  maxLength={1000}
                  placeholder="Indica las acciones o requisitos que debe cumplir el becario."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La confirmación registra la decisión de coordinación; la consecuencia se aplica
                después mediante la acción correspondiente.
              </p>
            </>
          )}
        </form>
      </Modal>
    </>
  );
}
