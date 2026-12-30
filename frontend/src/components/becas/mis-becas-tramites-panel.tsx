"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible } from "@/lib/api/ms-becas/presentacion-beca";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import {
  ExternalLink,
  FileCheck2,
  Loader2,
  PauseCircle,
  RefreshCw,
} from "lucide-react";
import {
  AvisoExitoBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  SelectorPdfBeca,
} from "@/components/becas/campos-beca";
import { PermanenciaBecario } from "@/components/becas/evaluacion-permanencia";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, puedeEntregarReporte, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFecha,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { validarPdfBeca } from "@/lib/api/ms-becas/http";
import { consultarPausas, solicitarPausa } from "@/lib/api/ms-becas/pausas.service";
import {
  consultarRenovaciones,
  solicitarRenovacion,
} from "@/lib/api/ms-becas/renovaciones.service";
import {
  consultarReportesAcademicos,
  registrarReporteAcademico,
} from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  BecaDto,
  EstadoMatricula,
  PausaResumenDto,
  RenovacionResumenDto,
  ReporteAcademicoResumenDto,
  TipoPausa,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import type { UniversidadResumenDto } from "@/lib/api/ms-prg/types";
import { consultarUniversidades } from "@/lib/api/ms-prg/universidades.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  sanitizarEnteroPositivo,
  sanitizarMontoDecimal,
  validarEnteroEnRango,
  validarJustificacion,
  validarMontoMayorACero,
  validarPromedioPostulante,
} from "@/lib/validation/becas-form";

type ModalTramite = "renovacion" | "pausa" | "reporte" | null;
type TabTramite = "renovaciones" | "pausas" | "reportes";

function obtenerHoyLocalIso(): string {
  const ahora = new Date();
  return `${ahora.getFullYear()}-${String(ahora.getMonth() + 1).padStart(2, "0")}-${String(
    ahora.getDate(),
  ).padStart(2, "0")}`;
}

export function MisBecasTramitesPanel({
  beca,
  esBecario,
}: {
  beca: BecaDto;
  esBecario: boolean;
}) {
  const hoyIso = useMemo(() => obtenerHoyLocalIso(), []);
  const estaActiva = beca.estado.toUpperCase() === "ACTIVA";
  const puedeSolicitar = esBecario && estaActiva;
  const puedeReportar = puedeEntregarReporte(beca, esBecario);

  const [tab, setTab] = useState<TabTramite>("reportes");
  const [modal, setModal] = useState<ModalTramite>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);

  // Catálogos legibles
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [universidades, setUniversidades] = useState<UniversidadResumenDto[]>([]);

  // Registros propios de la beca
  const [cargando, setCargando] = useState(false);
  const [renovaciones, setRenovaciones] = useState<RenovacionResumenDto[]>([]);
  const [pausas, setPausas] = useState<PausaResumenDto[]>([]);
  const [errorReportes, setErrorReportes] = useState<unknown>(null);
  const [reportes, setReportes] = useState<ReporteAcademicoResumenDto[]>([]);

  // Form renovación
  const [periodoRenovacionId, setPeriodoRenovacionId] = useState("");
  const [montoRenovacion, setMontoRenovacion] = useState("");
  const [tocadosRenov, setTocadosRenov] = useState<Record<string, boolean>>({});

  // Form pausa
  const [tipoPausa, setTipoPausa] = useState<TipoPausa>("PAUSA");
  const [motivoPausa, setMotivoPausa] = useState("");
  const [fechaInicioPausa, setFechaInicioPausa] = useState(hoyIso);
  const [fechaFinPausa, setFechaFinPausa] = useState("");
  const [duracionPausa, setDuracionPausa] = useState("1");
  const [archivoPausa, setArchivoPausa] = useState<File | null>(null);
  const [tocadosPausa, setTocadosPausa] = useState<Record<string, boolean>>({});

  // Form reporte académico
  const [periodoReporteId, setPeriodoReporteId] = useState("");
  const [universidadReporteId, setUniversidadReporteId] = useState("");
  const [promedioReporte, setPromedioReporte] = useState("");
  const [aprobadas, setAprobadas] = useState("");
  const [reprobadas, setReprobadas] = useState("0");
  const [cursando, setCursando] = useState("0");
  const [creditos, setCreditos] = useState("");
  const [archivoServicio, setArchivoServicio] = useState<File | null>(null);
  const horasRequeridas = beca.oferta?.condicionesSnapshot?.horasServicioPorPeriodo ?? 0;
  const [horasServicio, setHorasServicio] = useState("");
  const [estadoMatricula, setEstadoMatricula] = useState<EstadoMatricula>("MATRICULADO");
  const [archivoReporte, setArchivoReporte] = useState<File | null>(null);
  const [tocadosReporte, setTocadosReporte] = useState<Record<string, boolean>>({});

  const cargarDatos = useCallback(async () => {
    setCargando(true);
    const [perRes, uniRes, renRes, pauRes, repRes] = await Promise.allSettled([
      listarPeriodosAcademicos(),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
      esBecario
        ? consultarRenovaciones({ becaId: beca.becaId, pagina: 1, tamanoPagina: 20 })
        : Promise.resolve(null),
      esBecario
        ? consultarPausas({ becaId: beca.becaId, pagina: 1, tamanoPagina: 20 })
        : Promise.resolve(null),
      esBecario
        ? consultarReportesAcademicos({ becaId: beca.becaId, pagina: 1, tamanoPagina: 20 })
        : Promise.resolve(null),
    ]);

    if (perRes.status === "fulfilled") setPeriodos(perRes.value ?? []);
    if (uniRes.status === "fulfilled") setUniversidades(uniRes.value.items ?? []);
    setRenovaciones(
      renRes.status === "fulfilled" && renRes.value ? (renRes.value.items ?? []) : [],
    );
    setPausas(
      pauRes.status === "fulfilled" && pauRes.value ? (pauRes.value.items ?? []) : [],
    );
    setErrorReportes(repRes.status === "rejected" ? repRes.reason : null);
    setReportes(
      repRes.status === "fulfilled" && repRes.value ? (repRes.value.items ?? []) : [],
    );
    setCargando(false);
  }, [beca.becaId, esBecario]);

  useEffect(() => {
    void cargarDatos();
  }, [cargarDatos]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const periodosNoFinalizados = useMemo(
    () => periodos.filter((p) => p.estado !== "FINALIZADO"),
    [periodos],
  );

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    mapa.set(beca.becaId, beca.nombrePrograma ?? "Tu beca");
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    universidades.forEach((u) => mapa.set(u.id, u.nombre));
    return mapa;
  }, [beca.becaId, beca.nombrePrograma, periodos, universidades]);

  const errorMontoRenov = validarMontoMayorACero(montoRenovacion, "El monto solicitado");
  const errorMotivoPausa = validarJustificacion(motivoPausa, 10, "El motivo de la pausa", 500);
  const errorDuracionPausa = validarEnteroEnRango(
    duracionPausa,
    1,
    10,
    "La duración en periodos",
  );
  const errorPromedio = validarPromedioPostulante(promedioReporte);

  function abrirModal(tipo: ModalTramite) {
    setErrorModal(null);
    setModal(tipo);
    if (tipo === "renovacion") {
      const siguiente = periodosNoFinalizados.find(
        (p) => p.id !== beca.periodoVigenteActualId,
      );
      setPeriodoRenovacionId(siguiente?.id ?? periodosNoFinalizados[0]?.id ?? "");
      setMontoRenovacion(
        beca.montoComprometidoPeriodoActual > 0
          ? beca.montoComprometidoPeriodoActual.toFixed(2)
          : "",
      );
      setTocadosRenov({});
    } else if (tipo === "pausa") {
      setTipoPausa("PAUSA");
      setMotivoPausa("");
      setFechaInicioPausa(hoyIso);
      setFechaFinPausa("");
      setDuracionPausa("1");
      setArchivoPausa(null);
      setTocadosPausa({});
    } else if (tipo === "reporte") {
      setPeriodoReporteId(
        beca.periodoVigenteActualId ||
          periodos.find((p) => p.esActual)?.id ||
          periodos[0]?.id ||
          "",
      );
      setUniversidadReporteId(universidades[0]?.id ?? "");
      setPromedioReporte("");
      setAprobadas("");
      setReprobadas("0");
      setCursando("0");
      setCreditos("");
      setHorasServicio("");
      setArchivoServicio(null);
      setEstadoMatricula("MATRICULADO");
      setArchivoReporte(null);
      setTocadosReporte({});
    }
  }

  async function manejarEnviarRenovacion(event: FormEvent) {
    event.preventDefault();
    setTocadosRenov({ monto: true });
    setErrorModal(null);
    if (!periodoRenovacionId) {
      setErrorModal(new Error("Selecciona el periodo académico que deseas solicitar."));
      return;
    }
    if (errorMontoRenov) return;

    setProcesando(true);
    try {
      await solicitarRenovacion(beca.becaId, {
        periodoSolicitadoId: periodoRenovacionId,
        montoSolicitado: Number(montoRenovacion),
      });
      setModal(null);
      setTab("renovaciones");
      setMensajeExito("Tu solicitud de renovación fue registrada correctamente.");
      await cargarDatos();
    } catch (err) {
      setErrorModal(err);
    } finally {
      setProcesando(false);
    }
  }

  async function manejarEnviarPausa(event: FormEvent) {
    event.preventDefault();
    setTocadosPausa({ motivo: true, duracion: true });
    setErrorModal(null);
    if (errorMotivoPausa || errorDuracionPausa) return;
    if (!fechaInicioPausa || !fechaFinPausa) {
      setErrorModal(new Error("Indica las fechas de inicio y retorno estimado."));
      return;
    }
    if (fechaFinPausa < fechaInicioPausa) {
      setErrorModal(
        new Error("La fecha de retorno estimado no puede ser anterior al inicio."),
      );
      return;
    }
    if (!archivoPausa) {
      setErrorModal(new Error("Adjunta el documento de soporte en formato PDF."));
      return;
    }
    const errPdf = await validarPdfBeca(archivoPausa);
    if (errPdf) {
      setErrorModal(new Error(errPdf));
      return;
    }

    setProcesando(true);
    try {
      await solicitarPausa(beca.becaId, {
        tipoPausa,
        motivo: motivoPausa.trim(),
        fechaInicio: fechaInicioPausa,
        fechaFinEstimada: fechaFinPausa,
        duracionPeriodosSolicitada: Number.parseInt(duracionPausa, 10),
        archivo: archivoPausa,
      });
      setModal(null);
      setTab("pausas");
      setMensajeExito("Tu solicitud de pausa fue enviada correctamente.");
      await cargarDatos();
    } catch (err) {
      setErrorModal(err);
    } finally {
      setProcesando(false);
    }
  }

  async function manejarEnviarReporte(event: FormEvent) {
    event.preventDefault();
    setTocadosReporte({ promedio: true });
    setErrorModal(null);
    if (!periodoReporteId) {
      setErrorModal(new Error("Selecciona el periodo académico del reporte."));
      return;
    }
    if (!universidadReporteId) {
      setErrorModal(new Error("Selecciona tu universidad aliada."));
      return;
    }
    if (errorPromedio) return;

    const numAprobadas = Number.parseInt(aprobadas || "0", 10);
    const numReprobadas = Number.parseInt(reprobadas || "0", 10);
    const numCursando = Number.parseInt(cursando || "0", 10);
    const numCreditos = Number.parseInt(creditos || "0", 10);
    const numHoras = horasServicio.trim()
      ? Number.parseInt(horasServicio, 10)
      : null;

    if (horasRequeridas > 0 && numHoras === null) {
      setErrorModal(new Error("Indica las horas de servicio cumplidas. Escribe 0 si no realizaste ninguna."));
      return;
    }
    if (numCreditos > 0 && numAprobadas === 0) {
      setErrorModal(
        new Error("No puedes registrar créditos aprobados sin materias aprobadas."),
      );
      return;
    }
    if (numCursando > 0 && estadoMatricula !== "MATRICULADO") {
      setErrorModal(
        new Error("Solo un estudiante matriculado puede tener materias en curso."),
      );
      return;
    }
    if (!archivoReporte) {
      setErrorModal(new Error("Adjunta tu constancia de notas en formato PDF."));
      return;
    }
    const errPdf = await validarPdfBeca(archivoReporte);
    if (errPdf) {
      setErrorModal(new Error(errPdf));
      return;
    }

    setProcesando(true);
    try {
      await registrarReporteAcademico(beca.becaId, {
        periodoAcademicoId: periodoReporteId,
        universidadAliadaId: universidadReporteId,
        promedioPeriodo: Number(promedioReporte),
        materiasAprobadas: numAprobadas,
        materiasReprobadas: numReprobadas,
        materiasCursando: numCursando,
        creditosAprobados: numCreditos,
        estadoMatricula,
        horasServicioCumplidas: numHoras,
        archivoServicio,
        archivo: archivoReporte,
      });
      setModal(null);
      setTab("reportes");
      setMensajeExito("Tu reporte académico fue registrado correctamente.");
      await cargarDatos();
    } catch (err) {
      setErrorModal(err);
    } finally {
      setProcesando(false);
    }
  }

  const errorModalHumanizado = useMemo(
    () => (errorModal ? humanizarErrorServidor(errorModal, mapaNombresErrores) : null),
    [errorModal, mapaNombresErrores],
  );

  return (
    <section className="space-y-4 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
      <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
        <div>
          <h3 className="font-display text-base font-bold text-[#0F172A]">
            Mis trámites académicos y solicitudes
          </h3>
          <p className="mt-0.5 text-xs text-[#64748B]">
            {puedeSolicitar
              ? "Registra tu constancia académica, solicita la renovación del siguiente periodo o pide una pausa temporal."
              : !esBecario
                ? "Estos trámites se habilitan automáticamente cuando tu cuenta recibe el rol de becario."
                : puedeReportar
                  ? "Durante la pausa puedes presentar una nueva constancia académica para solicitar la reactivación."
                  : "Los nuevos trámites están disponibles únicamente cuando tu beca se encuentra Activa."}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            disabled={!puedeReportar}
            onClick={() => abrirModal("reporte")}
            className={CLASE_BOTON_PRIMARIO}
          >
            <FileCheck2 className="h-4 w-4" />
            Reporte académico
          </button>
          <button
            type="button"
            disabled={!puedeSolicitar}
            onClick={() => abrirModal("renovacion")}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <RefreshCw className="h-3.5 w-3.5" />
            Solicitar renovación
          </button>
          <button
            type="button"
            disabled={!puedeSolicitar}
            onClick={() => abrirModal("pausa")}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <PauseCircle className="h-3.5 w-3.5" />
            Solicitar pausa
          </button>
        </div>
      </div>

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {esBecario && (
        <>
          <div className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-1">
            {(
              [
                { key: "reportes", label: errorReportes ? "Reportes" : `Reportes (${reportes.length})` },
                { key: "renovaciones", label: `Renovaciones (${renovaciones.length})` },
                { key: "pausas", label: `Pausas (${pausas.length})` },
              ] as const
            ).map((item) => (
              <button
                key={item.key}
                type="button"
                onClick={() => setTab(item.key)}
                className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors ${
                  tab === item.key
                    ? "bg-white text-[#EA580C] shadow-2xs"
                    : "text-[#475569] hover:text-[#0F172A]"
                }`}
              >
                {item.label}
              </button>
            ))}
          </div>

          {cargando ? (
            <Skeleton className="h-24 w-full rounded-xl" />
          ) : tab === "reportes" ? (
            errorReportes ? (
              <div className="space-y-2">
                <ProblemAlert
                  error={humanizarErrorServidor(errorReportes, mapaNombresErrores)}
                  ocultarMetadatosTecnicos
                />
                <button type="button" className={CLASE_BOTON_SECUNDARIO} onClick={() => void cargarDatos()}>
                  Reintentar consulta de reportes
                </button>
              </div>
            ) : reportes.length === 0 ? (
              <p className="text-xs text-[#64748B]">
                Aún no has registrado reportes académicos para esta beca.
              </p>
            ) : (
              <div className="space-y-2">
                {reportes.map((rep) => (
                  <div
                    key={rep.id}
                    className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs"
                  >
                    <div>
                      <p className="font-semibold text-[#0F172A]">
                        {mapaPeriodos.get(rep.periodoAcademicoId) ?? "Periodo académico"} ·
                        Promedio {rep.promedioPeriodo.toFixed(2)} / 20
                      </p>
                      <p className="mt-0.5 text-[#64748B]">
                        {rep.materiasAprobadas} aprobadas · {rep.materiasReprobadas} reprobadas ·{" "}
                        {etiquetaCodigo(rep.estadoMatricula)}
                      </p>
                    </div>
                    <div className="flex items-center gap-2">
                      {rep.urlComprobanteNotasFirebase && (
                        <a
                          href={rep.urlComprobanteNotasFirebase}
                          target="_blank"
                          rel="noreferrer"
                          className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                          PDF
                        </a>
                      )}
                      <Badge variant={varianteEstado(rep.estado)}>
                        {etiquetaCodigo(rep.estado)}
                      </Badge>
                    </div>
                    <PermanenciaBecario evaluacion={rep.evaluacion} />
                  </div>
                ))}
              </div>
            )
          ) : tab === "renovaciones" ? (
            renovaciones.length === 0 ? (
              <p className="text-xs text-[#64748B]">
                Aún no tienes solicitudes de renovación registradas para esta beca.
              </p>
            ) : (
              <div className="space-y-2">
                {renovaciones.map((ren) => (
                  <div
                    key={ren.id}
                    className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs"
                  >
                    <div>
                      <p className="font-semibold text-[#0F172A]">
                        {mapaPeriodos.get(ren.periodoSolicitadoId) ?? "Periodo solicitado"} ·{" "}
                        {formatearMonedaUsd(ren.montoSolicitado)}
                      </p>
                      <p className="mt-0.5 text-[#64748B]">
                        Ventana hasta {formatearFecha(ren.fechaLimiteVentanaRenovacion)}
                        {ren.motivoDecision ? ` · ${textoVisible(ren.motivoDecision, "—")}` : ""}
                      </p>
                    </div>
                    <Badge variant={varianteEstado(ren.estado)}>
                      {etiquetaCodigo(ren.estado)}
                    </Badge>
                  </div>
                ))}
              </div>
            )
          ) : pausas.length === 0 ? (
            <p className="text-xs text-[#64748B]">
              Aún no tienes solicitudes de pausa o aplazamiento registradas para esta beca.
            </p>
          ) : (
            <div className="space-y-2">
              {pausas.map((pau) => (
                <div
                  key={pau.pausaId}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs"
                >
                  <div>
                    <p className="font-semibold text-[#0F172A]">
                      {etiquetaCodigo(pau.tipoPausa)}
                      {codigoVisible(pau.numeroSolicitud) && ` · ${codigoVisible(pau.numeroSolicitud)}`}
                    </p>
                    <p className="mt-0.5 text-[#64748B]">
                      {formatearFecha(pau.fechaInicio)} al {formatearFecha(pau.fechaFinEstimada)}{" "}
                      · {pau.duracionPeriodosSolicitada}{" "}
                      {pau.duracionPeriodosSolicitada === 1 ? "periodo" : "periodos"}
                    </p>
                  </div>
                  <div className="flex items-center gap-2">
                    {pau.urlSoportePdf && (
                      <a
                        href={pau.urlSoportePdf}
                        target="_blank"
                        rel="noreferrer"
                        className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                      >
                        <ExternalLink className="h-3.5 w-3.5" />
                        Soporte
                      </a>
                    )}
                    <Badge variant={varianteEstado(pau.estado)}>
                      {etiquetaCodigo(pau.estado)}
                    </Badge>
                  </div>
                </div>
              ))}
            </div>
          )}
        </>
      )}

      {/* Modal: Solicitar renovación */}
      <Modal
        open={modal === "renovacion"}
        onClose={() => setModal(null)}
        title="Solicitar renovación de beca"
        subtitle={beca.nombrePrograma ?? "Programa de beca"}
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModal(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-solicitar-renovacion"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              Enviar solicitud
            </button>
          </>
        }
      >
        <form
          id="form-solicitar-renovacion"
          onSubmit={(event) => void manejarEnviarRenovacion(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorModalHumanizado) && (
            <ProblemAlert
              error={errorModalHumanizado}
              onDismiss={() => setErrorModal(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <div>
            <label className={CLASE_ETIQUETA_BECA}>
              Periodo académico solicitado <span className="text-[#EF4444]">*</span>
            </label>
            <select
              value={periodoRenovacionId}
              onChange={(event) => setPeriodoRenovacionId(event.target.value)}
              className={CLASE_CAMPO_BECA}
            >
              <option value="">Selecciona un periodo...</option>
              {periodosNoFinalizados.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.codigo} · {p.nombre}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className={CLASE_ETIQUETA_BECA}>
              Monto solicitado (USD) <span className="text-[#EF4444]">*</span>
            </label>
            <input
              type="text"
              inputMode="decimal"
              value={montoRenovacion}
              onChange={(event) =>
                setMontoRenovacion(sanitizarMontoDecimal(event.target.value))
              }
              onBlur={() => setTocadosRenov({ monto: true })}
              placeholder="1500.00"
              className={CLASE_CAMPO_BECA}
            />
            {tocadosRenov.monto && errorMontoRenov && (
              <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorMontoRenov}</p>
            )}
          </div>
        </form>
      </Modal>

      {/* Modal: Solicitar pausa */}
      <Modal
        open={modal === "pausa"}
        onClose={() => setModal(null)}
        title="Solicitar pausa o aplazamiento"
        subtitle={`${beca.nombrePrograma ?? "Tu beca"} · Adjunta tu respaldo en formato PDF (máx. 5 MB)`}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModal(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-solicitar-pausa"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              Enviar solicitud
            </button>
          </>
        }
      >
        <form
          id="form-solicitar-pausa"
          onSubmit={(event) => void manejarEnviarPausa(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorModalHumanizado) && (
            <ProblemAlert
              error={errorModalHumanizado}
              onDismiss={() => setErrorModal(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Tipo de solicitud</label>
              <select
                value={tipoPausa}
                onChange={(event) =>
                  setTipoPausa(
                    event.target.value === "APLAZAMIENTO" ? "APLAZAMIENTO" : "PAUSA",
                  )
                }
                className={CLASE_CAMPO_BECA}
              >
                <option value="PAUSA">Pausa temporal</option>
                <option value="APLAZAMIENTO">Aplazamiento académico</option>
              </select>
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Duración (periodos) <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                inputMode="numeric"
                value={duracionPausa}
                onChange={(event) =>
                  setDuracionPausa(sanitizarEnteroPositivo(event.target.value, 2))
                }
                onBlur={() =>
                  setTocadosPausa((prev) => ({ ...prev, duracion: true }))
                }
                className={CLASE_CAMPO_BECA}
              />
              {tocadosPausa.duracion && errorDuracionPausa && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorDuracionPausa}
                </p>
              )}
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Fecha de inicio <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="date"
                min={hoyIso}
                value={fechaInicioPausa}
                onChange={(event) => setFechaInicioPausa(event.target.value)}
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Fecha estimada de retorno <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="date"
                min={fechaInicioPausa || hoyIso}
                value={fechaFinPausa}
                onChange={(event) => setFechaFinPausa(event.target.value)}
                className={CLASE_CAMPO_BECA}
              />
            </div>
          </div>

          <div>
            <label className={CLASE_ETIQUETA_BECA}>
              Motivo detallado <span className="text-[#EF4444]">*</span>
            </label>
            <textarea
              maxLength={500}
              value={motivoPausa}
              onChange={(event) => setMotivoPausa(event.target.value)}
              onBlur={() => setTocadosPausa((prev) => ({ ...prev, motivo: true }))}
              placeholder="Explica brevemente el motivo de tu solicitud (mínimo 10 caracteres)..."
              className={CLASE_AREA_BECA}
            />
            {tocadosPausa.motivo && errorMotivoPausa && (
              <p className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorMotivoPausa}
              </p>
            )}
          </div>

          <SelectorPdfBeca
            archivo={archivoPausa}
            onCambiar={setArchivoPausa}
            label="Documento de soporte (PDF)"
          />
        </form>
      </Modal>

      {/* Modal: Registrar reporte académico */}
      <Modal
        open={modal === "reporte"}
        onClose={() => setModal(null)}
        title="Registrar reporte académico"
        subtitle={`${beca.nombrePrograma ?? "Tu beca"} · Constancia oficial de calificaciones en PDF (máx. 5 MB)`}
        maxWidthClass="max-w-xl"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModal(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-reporte-becario"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              Registrar reporte
            </button>
          </>
        }
      >
        <form
          id="form-reporte-becario"
          onSubmit={(event) => void manejarEnviarReporte(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorModalHumanizado) && (
            <ProblemAlert
              error={errorModalHumanizado}
              onDismiss={() => setErrorModal(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Periodo académico <span className="text-[#EF4444]">*</span>
              </label>
              <select
                value={periodoReporteId}
                onChange={(event) => setPeriodoReporteId(event.target.value)}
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
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Universidad aliada <span className="text-[#EF4444]">*</span>
              </label>
              <select
                value={universidadReporteId}
                onChange={(event) => setUniversidadReporteId(event.target.value)}
                className={CLASE_CAMPO_BECA}
              >
                <option value="">Selecciona tu universidad...</option>
                {universidades.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.nombre}
                  </option>
                ))}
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
                value={promedioReporte}
                onChange={(event) =>
                  setPromedioReporte(sanitizarMontoDecimal(event.target.value))
                }
                onBlur={() => setTocadosReporte({ promedio: true })}
                placeholder="17.50"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosReporte.promedio && errorPromedio && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorPromedio}
                </p>
              )}
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias aprobadas</label>
              <input
                type="text"
                inputMode="numeric"
                value={aprobadas}
                onChange={(event) =>
                  setAprobadas(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias reprobadas</label>
              <input
                type="text"
                inputMode="numeric"
                value={reprobadas}
                onChange={(event) =>
                  setReprobadas(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Materias en curso</label>
              <input
                type="text"
                inputMode="numeric"
                value={cursando}
                onChange={(event) =>
                  setCursando(sanitizarEnteroPositivo(event.target.value, 2))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Créditos aprobados</label>
              <input
                type="text"
                inputMode="numeric"
                value={creditos}
                onChange={(event) =>
                  setCreditos(sanitizarEnteroPositivo(event.target.value, 3))
                }
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Horas de servicio</label>
              <input
                type="text"
                inputMode="numeric"
                value={horasServicio}
                onChange={(event) => {
                  const valor = sanitizarEnteroPositivo(event.target.value, 4);
                  setHorasServicio(valor);
                  if (!Number(valor)) setArchivoServicio(null);
                }}
                placeholder={horasRequeridas > 0 ? "Horas cumplidas" : "Opcional"}
                className={CLASE_CAMPO_BECA}
              />
              {horasRequeridas > 0 && (
                <p className="mt-1 text-xs text-[#475569]">
                  El programa exige {horasRequeridas} h. Escribe 0 si no realizaste ninguna.
                </p>
              )}
            </div>
          </div>

          <div>
            <label className={CLASE_ETIQUETA_BECA}>Estado de matrícula</label>
            <select
              value={estadoMatricula}
              onChange={(event) =>
                setEstadoMatricula(event.target.value as EstadoMatricula)
              }
              className={CLASE_CAMPO_BECA}
            >
              <option value="MATRICULADO">Matriculado</option>
              <option value="NO_MATRICULADO">No matriculado</option>
              <option value="RETIRADO">Retirado</option>
            </select>
          </div>

          {Number(horasServicio) > 0 && (
            <SelectorPdfBeca
              archivo={archivoServicio}
              onCambiar={setArchivoServicio}
              label="Comprobante de horas de servicio (PDF)"
            />
          )}

          <SelectorPdfBeca
            archivo={archivoReporte}
            onCambiar={setArchivoReporte}
            label="Constancia de notas (PDF)"
          />
        </form>
      </Modal>
    </section>
  );
}
