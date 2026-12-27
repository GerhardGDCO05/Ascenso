"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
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
  CLASE_BOTON_PELIGRO,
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
  formatearMonedaUsd,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
  validarPdfBeca,
} from "@/lib/api/ms-becas/http";
import {
  cargarCompromiso,
  consultarBecas,
  obtenerBeca,
  reanudarBeca,
  revisarCompromiso,
  revocarBeca,
  suspenderBeca,
} from "@/lib/api/ms-becas/becas.service";
import type {
  BecaDto,
  PaginaBecasDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.otorgadas;

type AccionBeca =
  | "suspender"
  | "reanudar"
  | "revocar"
  | "cargar-compromiso"
  | "revisar-compromiso";

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function etiquetaAccion(accion: AccionBeca | null): string {
  switch (accion) {
    case "suspender":
      return "Suspender beca";
    case "reanudar":
      return "Reanudar beca";
    case "revocar":
      return "Revocar beca definitivamente";
    case "cargar-compromiso":
      return "Cargar compromiso firmado";
    case "revisar-compromiso":
      return "Revisar compromiso";
    default:
      return "";
  }
}

export function OtorgadasView() {
  const router = useRouter();
  const {
    esAdminBeca,
    esBecario,
    esUsuarioExternoPortal,
    puedeAccederPanelBecas,
    cargandoSesion,
  } = usePermisosBeca();

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaBecasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [becaIdInput, setBecaIdInput] = useState("");
  const [beca, setBeca] = useState<BecaDto | null>(null);
  const [buscandoBeca, setBuscandoBeca] = useState(false);
  const [errorConsultaBeca, setErrorConsultaBeca] = useState<unknown>(null);
  const [errorValidacionBeca, setErrorValidacionBeca] = useState<string | null>(null);

  const [accionModal, setAccionModal] = useState<AccionBeca | null>(null);
  const [procesandoAccion, setProcesandoAccion] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Suspender
  const [motivoSuspension, setMotivoSuspension] = useState("");
  const [requisitosReanudar, setRequisitosReanudar] = useState("");
  const [fechaInicioSuspension, setFechaInicioSuspension] = useState("");
  const [fechaRevisionSuspension, setFechaRevisionSuspension] = useState("");
  const [esIndefinida, setEsIndefinida] = useState(false);
  const [justificacionSuspension, setJustificacionSuspension] = useState("");

  // Reanudar / revocar
  const [justificacionReanudar, setJustificacionReanudar] = useState("");
  const [justificacionRevocacion, setJustificacionRevocacion] = useState("");
  const [codigoOtpRevocacion, setCodigoOtpRevocacion] = useState("");
  const [autorizacionOtpRevocacion, setAutorizacionOtpRevocacion] = useState("");

  // Compromiso
  const [archivoCompromiso, setArchivoCompromiso] = useState<File | null>(null);
  const [aprobarCompromiso, setAprobarCompromiso] = useState(true);
  const [observacionesCompromiso, setObservacionesCompromiso] = useState("");

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      const search = typeof window !== "undefined" ? window.location.search : "";
      router.replace(`/mis-becas${search}`);
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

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
        busqueda: idFiltro(filtrosAplicados["Buscar beca"]),
        periodoAcademicoId: idFiltro(filtrosAplicados["Periodo académico"]),
        estado: idFiltro(filtrosAplicados["Estado"]),
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(errorVisibleBeca(err));
    } finally {
      setCargandoLista(false);
    }
  }, [cargandoSesion, esUsuarioExternoPortal, puedeAccederPanelBecas, pagina, filtrosAplicados]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const cargarBeca = useCallback(async (id: string) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacionBeca("Ingresa un identificador de beca válido (UUID).");
      return;
    }

    setBuscandoBeca(true);
    setErrorValidacionBeca(null);
    setErrorConsultaBeca(null);
    try {
      const data = await obtenerBeca(limpio);
      setBeca(data);
      setBecaIdInput(data.becaId);
    } catch (err) {
      setBeca(null);
      setErrorConsultaBeca(errorVisibleBeca(err));
    } finally {
      setBuscandoBeca(false);
    }
  }, []);

  useEffect(() => {
    if (typeof window === "undefined") return;
    const becaIdParam = new URLSearchParams(window.location.search).get("becaId")?.trim();
    if (becaIdParam && esGuidValido(becaIdParam)) {
      setBecaIdInput(becaIdParam);
      void cargarBeca(becaIdParam);
    }
  }, [cargarBeca]);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const becas = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Se habilitará con el listado de becas" },
        { value: "—", footer: "Estado vigente" },
        { value: "—", footer: "Histórico de becas" },
        { value: "—", footer: "Requieren revisión" },
      ];
    }

    const activas = becas.filter((b) => b.estado === "ACTIVA").length;
    const cerradas = becas.filter(
      (b) => b.estado === "CONCLUIDA" || b.estado === "REVOCADA",
    ).length;

    return [
      { value: String(datos.totalRegistros), footer: "Becas registradas en el servicio" },
      { value: String(activas), footer: "Activas en la página visible" },
      { value: String(cerradas), footer: "Concluidas o revocadas en la página" },
      { value: "—", footer: "Sin indicador de alertas en el contrato actual" },
    ];
  }, [datos, becas]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirAccion(accion: AccionBeca) {
    setAccionModal(accion);
    setErrorAccion(null);
    setMotivoSuspension("");
    setRequisitosReanudar("");
    setFechaInicioSuspension("");
    setFechaRevisionSuspension("");
    setEsIndefinida(false);
    setJustificacionSuspension("");
    setJustificacionReanudar("");
    setJustificacionRevocacion("");
    setCodigoOtpRevocacion("");
    setAutorizacionOtpRevocacion("");
    setArchivoCompromiso(null);
    setAprobarCompromiso(true);
    setObservacionesCompromiso("");
  }

  async function manejarAccion(event: FormEvent) {
    event.preventDefault();
    if (!beca || !accionModal) return;

    setErrorAccion(null);
    setProcesandoAccion(true);

    try {
      if (accionModal === "suspender") {
        const motivo = motivoSuspension.trim();
        const requisitos = requisitosReanudar.trim();
        const justificacion = justificacionSuspension.trim();
        const fechaInicio = fechaInicioSuspension.trim();
        const fechaRevision = fechaRevisionSuspension.trim();

        if (motivo.length < 10) {
          throw new Error("El motivo de la suspensión debe tener al menos 10 caracteres.");
        }
        if (!requisitos) {
          throw new Error("Indica los requisitos para reanudar la beca.");
        }
        if (!fechaInicio) {
          throw new Error("Indica la fecha de inicio de la suspensión.");
        }
        if (esIndefinida && fechaRevision) {
          throw new Error("Una suspensión indefinida no debe llevar fecha de revisión.");
        }
        if (!esIndefinida && !fechaRevision) {
          throw new Error(
            "Indica una fecha de revisión o marca la suspensión como indefinida.",
          );
        }
        if (!esIndefinida && fechaRevision < fechaInicio) {
          throw new Error("La fecha de revisión no puede ser anterior al inicio.");
        }
        if (justificacion.length < 10) {
          throw new Error("La justificación debe tener al menos 10 caracteres.");
        }

        const suspensionId = await suspenderBeca(beca.becaId, {
          motivo,
          requisitosParaReanudar: requisitos,
          fechaInicio,
          fechaRevision: esIndefinida ? null : fechaRevision,
          esIndefinida,
          justificacion,
        });
        setMensajeExito(
          `Beca suspendida correctamente. Identificador de suspensión: ${truncarGuid(suspensionId)}.`,
        );
      } else if (accionModal === "reanudar") {
        const justificacion = justificacionReanudar.trim();
        if (justificacion.length < 10) {
          throw new Error("La justificación debe tener al menos 10 caracteres.");
        }
        const suspensionId = await reanudarBeca(beca.becaId, { justificacion });
        setMensajeExito(
          `Beca reanudada correctamente. Identificador de suspensión: ${truncarGuid(suspensionId)}.`,
        );
      } else if (accionModal === "revocar") {
        const justificacion = justificacionRevocacion.trim();
        const codigoOtp = codigoOtpRevocacion.trim();
        const autorizacionOtpId = autorizacionOtpRevocacion.trim();

        if (justificacion.length < 10) {
          throw new Error("La justificación debe tener al menos 10 caracteres.");
        }
        if (!codigoOtp) {
          throw new Error("Ingresa el código OTP de revocación.");
        }
        if (!esGuidValido(autorizacionOtpId)) {
          throw new Error("Ingresa un identificador de autorización OTP válido (UUID).");
        }

        await revocarBeca(
          beca.becaId,
          { justificacion, codigoOtp },
          { autorizacionOtpId },
        );
        setMensajeExito("Beca revocada definitivamente.");
      } else if (accionModal === "cargar-compromiso") {
        if (!archivoCompromiso) {
          throw new Error("Selecciona el compromiso firmado en PDF.");
        }
        const errorPdf = await validarPdfBeca(archivoCompromiso);
        if (errorPdf) {
          throw new Error(errorPdf);
        }

        const resultado = await cargarCompromiso(beca.becaId, archivoCompromiso);
        setMensajeExito(
          `Compromiso cargado (intento ${resultado.numeroIntentoCarga}). Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
      } else if (accionModal === "revisar-compromiso") {
        const compromiso = beca.compromiso;
        if (!compromiso) {
          throw new Error("La beca no tiene un compromiso disponible para revisar.");
        }
        const observaciones = observacionesCompromiso.trim();
        if (observaciones.length > 1000) {
          throw new Error("Las observaciones no pueden superar 1000 caracteres.");
        }
        if (!aprobarCompromiso && !observaciones) {
          throw new Error("Debes indicar observaciones al rechazar el compromiso.");
        }

        const resultado = await revisarCompromiso(compromiso.compromisoId, {
          aprobar: aprobarCompromiso,
          observaciones: observaciones || null,
        });
        setMensajeExito(
          `Compromiso revisado. Estado: ${etiquetaCodigo(resultado.estado)} · Desembolso ${resultado.habilitadaParaDesembolso ? "habilitado" : "no habilitado"}.`,
        );
      }

      const becaIdActual = beca.becaId;
      setAccionModal(null);
      await cargarBeca(becaIdActual);
      if (!consultaPendiente) {
        void cargarLista();
      }
    } catch (err) {
      setErrorAccion(errorVisibleBeca(err));
    } finally {
      setProcesandoAccion(false);
    }
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar el listado de becas"
            : "Listado general de becas pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes consultar una beca por identificador cuando el servicio esté disponible."
            : "El servicio aún no expone el listado paginado de becas. Mientras tanto, consulta una beca por identificador para ver su detalle, compromiso y ciclo de vida."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  const puedeSuspender = Boolean(beca) && esAdminBeca && beca?.estado === "ACTIVA";
  const puedeReanudar = Boolean(beca) && esAdminBeca && beca?.estado === "SUSPENDIDA";
  const puedeRevocar =
    Boolean(beca) &&
    esAdminBeca &&
    (beca?.estado === "OTORGADA" ||
      beca?.estado === "ACTIVA" ||
      beca?.estado === "SUSPENDIDA");
  const compromiso = beca?.compromiso ?? null;
  const puedeCargarCompromiso =
    Boolean(beca) &&
    esBecario &&
    (compromiso === null ||
      compromiso.estado === "PENDIENTE_CARGA" ||
      compromiso.estado === "RECHAZADO");
  const puedeRevisarCompromiso =
    Boolean(beca) && esAdminBeca && compromiso?.estado === "EN_REVISION";

  return (
    <>
      <BecaSectionShell
        config={config}
        kpis={kpis}
        estado={
          cargandoLista
            ? { label: "Consultando becas...", variant: "neutral" }
            : datos
              ? { label: "Listado conectado", variant: "success" }
              : consultaPendiente
                ? { label: "Listado pendiente", variant: "warning" }
                : errorLista
                  ? { label: "Error de consulta", variant: "danger" }
                  : { label: config.status, variant: config.statusVariant }
        }
        filtros={crearFiltrosDesdeConfig(config, filtros, (label, valor) =>
          setFiltros((prev) => ({ ...prev, [label]: valor })),
        )}
        onAplicarFiltros={manejarAplicarFiltros}
        aplicandoFiltros={cargandoLista}
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !esAdminBeca && !esBecario && (
              <AvisoRolBeca mensaje="Esta sección es de solo lectura para tu cuenta." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={becas.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && becas.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "becas",
              }
            : undefined
        }
        descripcionTabla="Cartera de becas y consulta por identificador"
        despuesTabla={
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
              <div>
                <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                  Consulta de beca
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Ingresa el identificador de la beca para ver su detalle, compromiso y acciones de
                  ciclo de vida.
                </p>
              </div>
              <Badge variant="neutral">Consulta directa</Badge>
            </div>

            <form
              onSubmit={(event) => {
                event.preventDefault();
                void cargarBeca(becaIdInput);
              }}
              className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-start"
            >
              <div className="flex-1">
                <label className={CLASE_ETIQUETA_BECA} htmlFor="beca-id-consulta">
                  Identificador de la beca
                </label>
                <div className="relative mt-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                  <input
                    id="beca-id-consulta"
                    type="text"
                    value={becaIdInput}
                    onChange={(event) => setBecaIdInput(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} mt-0 pl-9 font-mono`}
                  />
                </div>
                {errorValidacionBeca && (
                  <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorValidacionBeca}</p>
                )}
              </div>
              <button
                type="submit"
                disabled={buscandoBeca}
                className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
              >
                {buscandoBeca && <Loader2 className="h-4 w-4 animate-spin" />}
                Consultar beca
              </button>
            </form>

            {Boolean(errorConsultaBeca) && (
              <ProblemAlert
                error={errorConsultaBeca}
                onDismiss={() => setErrorConsultaBeca(null)}
                className="mt-4"
              />
            )}

            {beca && !buscandoBeca && (
              <div className="mt-5 space-y-5 border-t border-[#F1F5F9] pt-5">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-base font-bold text-[#0F172A]">
                        {beca.codigoBeca || `Beca ${truncarGuid(beca.becaId)}`}
                      </h3>
                      <Badge variant={varianteEstado(beca.estado)} dot>
                        {etiquetaCodigo(beca.estado)}
                      </Badge>
                      {beca.permiteAcumulacion && <Badge variant="info">Acumulable</Badge>}
                    </div>
                    <p className="mt-1 font-mono text-[11px] text-[#64748B]">{beca.becaId}</p>
                  </div>
                  {beca.oferta?.urlCartaPdf && (
                    <a
                      href={beca.oferta.urlCartaPdf}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                      Ver carta de oferta
                    </a>
                  )}
                </div>

                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  <DatoResumenBeca label="Estudiante">
                    <span className="font-mono">
                      {truncarGuid(beca.postulanteEstudianteId)}
                    </span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Programa">
                    {beca.nombrePrograma ?? truncarGuid(beca.programaBecaId)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Periodo vigente">
                    <span className="font-mono">
                      {truncarGuid(beca.periodoVigenteActualId)}
                    </span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Avance del programa">
                    {beca.periodosCursados} de {beca.duracionTotalPeriodos} periodos
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Monto comprometido del periodo">
                    {formatearMonedaUsd(beca.montoComprometidoPeriodoActual)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Monto desembolsado del periodo">
                    {formatearMonedaUsd(beca.montoDesembolsadoPeriodoActual)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Cobertura aplicada">
                    {beca.coberturaAplicada.modalidad} ·{" "}
                    {beca.coberturaAplicada.porcentajeCobertura}% ·{" "}
                    {formatearMonedaUsd(beca.coberturaAplicada.montoFijoPeriodo)}{" "}
                    {beca.coberturaAplicada.moneda}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Habilitación de desembolso">
                    {beca.habilitadaParaDesembolso ? "Habilitada" : "No habilitada"}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Fecha de otorgamiento">
                    {formatearFechaHora(beca.fechaOtorgamiento)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Fecha de activación">
                    {formatearFechaHora(beca.fechaActivacion)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Conclusión o revocación">
                    {formatearFechaHora(beca.fechaConclusionORevocacion)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Tipo de cierre">
                    {beca.tipoCierre ? etiquetaCodigo(beca.tipoCierre) : "—"}
                  </DatoResumenBeca>
                </div>

                {beca.oferta && (
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs">
                    <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Oferta asociada
                    </p>
                    <div className="mt-2 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
                      <span>
                        Estado:{" "}
                        <strong className="text-[#0F172A]">
                          {etiquetaCodigo(beca.oferta.estado)}
                        </strong>
                      </span>
                      <span>
                        Monto por periodo:{" "}
                        <strong className="text-[#0F172A]">
                          {formatearMonedaUsd(beca.oferta.montoOfertaPorPeriodo)}
                        </strong>
                      </span>
                      <span>
                        Duración:{" "}
                        <strong className="text-[#0F172A]">
                          {beca.oferta.duracionPeriodos} periodos
                        </strong>
                      </span>
                      <span>
                        Vencimiento:{" "}
                        <strong className="text-[#0F172A]">
                          {formatearFecha(beca.oferta.fechaVencimientoAceptacion)}
                        </strong>
                      </span>
                      <span>
                        Promedio mínimo:{" "}
                        <strong className="text-[#0F172A]">
                          {beca.oferta.condicionesSnapshot.promedioMinimoRenovacion}
                        </strong>
                      </span>
                      <span>
                        Materias mínimas:{" "}
                        <strong className="text-[#0F172A]">
                          {beca.oferta.condicionesSnapshot.materiasMinimasAprobadas}
                        </strong>
                      </span>
                      <span>
                        Máximo reprobadas:{" "}
                        <strong className="text-[#0F172A]">
                          {beca.oferta.condicionesSnapshot.maximoMateriasReprobadas}
                        </strong>
                      </span>
                      <span>
                        Consecuencia:{" "}
                        <strong className="text-[#0F172A]">
                          {etiquetaCodigo(
                            beca.oferta.condicionesSnapshot.consecuenciaIncumplimiento,
                          )}
                        </strong>
                      </span>
                    </div>
                    {beca.oferta.motivoRechazoOAnulacion && (
                      <p className="mt-2 text-[#64748B]">
                        Motivo: {textoVisibleBeca(beca.oferta.motivoRechazoOAnulacion)}
                      </p>
                    )}
                  </div>
                )}

                {compromiso && (
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                          Compromiso del becario
                        </p>
                        <div className="mt-1 flex flex-wrap items-center gap-2">
                          <Badge variant={varianteEstado(compromiso.estado)} dot>
                            {etiquetaCodigo(compromiso.estado)}
                          </Badge>
                          <span className="text-[#64748B]">
                            Intento {compromiso.numeroIntentoCarga}
                          </span>
                        </div>
                      </div>
                      <div className="flex flex-wrap items-center gap-2">
                        {compromiso.urlPlantillaGenerada && (
                          <a
                            href={compromiso.urlPlantillaGenerada}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC]"
                          >
                            <ExternalLink className="h-3.5 w-3.5 text-[#64748B]" />
                            Ver plantilla
                          </a>
                        )}
                        {compromiso.urlPdfFirmado && (
                          <a
                            href={compromiso.urlPdfFirmado}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#FDBA74] bg-[#FFF7ED] px-3 text-xs font-semibold text-[#C2410C] shadow-xs transition-colors hover:bg-[#FFEDD5]"
                          >
                            <ExternalLink className="h-3.5 w-3.5" />
                            Ver PDF firmado
                          </a>
                        )}
                      </div>
                    </div>
                    <div className="mt-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                      <span>
                        Cargado: <strong>{formatearFechaHora(compromiso.fechaCargaFirma)}</strong>
                      </span>
                      <span>
                        Revisado: <strong>{formatearFechaHora(compromiso.fechaRevision)}</strong>
                      </span>
                      <span>
                        Revisor:{" "}
                        <strong className="font-mono">
                          {truncarGuid(compromiso.revisadoPorCoordinadorId)}
                        </strong>
                      </span>
                    </div>
                    {compromiso.observacionesRevision && (
                      <p className="mt-2 text-[#64748B]">
                        Observaciones: {textoVisibleBeca(compromiso.observacionesRevision)}
                      </p>
                    )}
                  </div>
                )}

                {(esAdminBeca || esBecario) && (
                  <div className="flex flex-wrap items-center gap-2 border-t border-[#F1F5F9] pt-4">
                    {esAdminBeca && (
                      <>
                        <button
                          type="button"
                          onClick={() => abrirAccion("suspender")}
                          disabled={!puedeSuspender}
                          title={
                            beca.estado !== "ACTIVA"
                              ? "Solo disponible para becas activas"
                              : "Suspender la beca con justificación"
                          }
                          className={CLASE_BOTON_SECUNDARIO}
                        >
                          Suspender
                        </button>
                        <button
                          type="button"
                          onClick={() => abrirAccion("reanudar")}
                          disabled={!puedeReanudar}
                          title={
                            beca.estado !== "SUSPENDIDA"
                              ? "Solo disponible para becas suspendidas"
                              : "Reanudar la beca con justificación"
                          }
                          className={CLASE_BOTON_SECUNDARIO}
                        >
                          Reanudar
                        </button>
                        <button
                          type="button"
                          onClick={() => abrirAccion("revocar")}
                          disabled={!puedeRevocar}
                          title="Revocar definitivamente la beca con OTP"
                          className={`${CLASE_BOTON_PELIGRO} h-10 px-4 text-sm`}
                        >
                          Revocar definitivamente
                        </button>
                      </>
                    )}
                    {esBecario && (
                      <button
                        type="button"
                        onClick={() => abrirAccion("cargar-compromiso")}
                        disabled={!puedeCargarCompromiso}
                        title="Cargar el compromiso firmado en PDF"
                        className={CLASE_BOTON_SECUNDARIO}
                      >
                        Cargar compromiso
                      </button>
                    )}
                    {esAdminBeca && (
                      <button
                        type="button"
                        onClick={() => abrirAccion("revisar-compromiso")}
                        disabled={!puedeRevisarCompromiso}
                        title={
                          compromiso?.estado !== "EN_REVISION"
                            ? "Solo disponible para compromisos en revisión"
                            : "Aprobar o rechazar el compromiso"
                        }
                        className={CLASE_BOTON_SECUNDARIO}
                      >
                        Revisar compromiso
                      </button>
                    )}
                  </div>
                )}

                {beca.historial.length > 0 && (
                  <div className="rounded-lg border border-[#E2E8F0] p-4 text-xs">
                    <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Últimos movimientos
                    </p>
                    <ul className="mt-2 space-y-2">
                      {beca.historial.slice(-4).reverse().map((evento) => (
                        <li
                          key={evento.historialId}
                          className="flex flex-col gap-0.5 border-b border-[#F1F5F9] pb-2 last:border-b-0 last:pb-0"
                        >
                          <span className="font-semibold text-[#0F172A]">
                            {etiquetaCodigo(evento.tipoEntidad)} ·{" "}
                            {evento.estadoBecaNuevo
                              ? etiquetaCodigo(evento.estadoBecaNuevo)
                              : evento.motivo}
                          </span>
                          <span className="text-[#64748B]">
                            {formatearFechaHora(evento.fechaCambio)} ·{" "}
                            {textoVisibleBeca(evento.justificacionDetallada ?? evento.motivo)}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </div>
            )}
          </section>
        }
      >
        {becas.map((item) => (
          <tr key={item.becaId} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-semibold text-[#0F172A]">
                {item.codigoBeca || truncarGuid(item.becaId)}
              </div>
              <div className="font-mono text-[10px] text-[#64748B]">
                {truncarGuid(item.postulanteEstudianteId)}
              </div>
            </td>
            <td className="px-4 py-3">
              <div className="font-medium text-[#0F172A]">
                {item.nombrePrograma ?? "Programa sin nombre"}
              </div>
              <div className="font-mono text-[10px] text-[#64748B]">
                {truncarGuid(item.programaBecaId)}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <div className="font-mono text-[11px]">
                {truncarGuid(item.periodoVigenteActualId)}
              </div>
              <div className="text-[10px] text-[#64748B]">
                {item.periodosCursados}/{item.duracionTotalPeriodos} periodos
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-medium text-[#0F172A]">
              {formatearMonedaUsd(item.montoComprometidoPeriodoActual)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <Badge variant={varianteEstado(item.estado)} dot>
                {etiquetaCodigo(item.estado)}
              </Badge>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <button
                type="button"
                onClick={() => {
                  setBecaIdInput(item.becaId);
                  void cargarBeca(item.becaId);
                }}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Ver detalle
              </button>
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={accionModal !== null}
        onClose={() => {
          if (!procesandoAccion) setAccionModal(null);
        }}
        title={etiquetaAccion(accionModal)}
        subtitle={
          beca
            ? `${beca.codigoBeca || truncarGuid(beca.becaId)} · ${etiquetaCodigo(beca.estado)}`
            : undefined
        }
        eyebrow="Ciclo de vida de la beca"
        maxWidthClass="max-w-xl"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorAccion) && (
              <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setAccionModal(null)}
                disabled={procesandoAccion}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-accion-beca"
                disabled={
                  procesandoAccion ||
                  (accionModal === "cargar-compromiso" && !archivoCompromiso) ||
                  (accionModal === "revisar-compromiso" &&
                    !aprobarCompromiso &&
                    observacionesCompromiso.trim().length === 0)
                }
                className={
                  accionModal === "revocar"
                    ? "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
                    : CLASE_BOTON_PRIMARIO
                }
              >
                {procesandoAccion && <Loader2 className="h-4 w-4 animate-spin" />}
                {accionModal === "suspender"
                  ? "Confirmar suspensión"
                  : accionModal === "reanudar"
                    ? "Confirmar reanudación"
                    : accionModal === "revocar"
                      ? "Confirmar revocación"
                      : accionModal === "cargar-compromiso"
                        ? "Cargar compromiso"
                        : "Registrar revisión"}
              </button>
            </div>
          </div>
        }
      >
        <form
          id="form-accion-beca"
          onSubmit={(event) => void manejarAccion(event)}
          className="space-y-4"
        >

          {accionModal === "suspender" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="suspension-motivo">
                  Motivo <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="suspension-motivo"
                  value={motivoSuspension}
                  onChange={(event) => setMotivoSuspension(event.target.value)}
                  minLength={10}
                  placeholder="Describe el motivo de la suspensión (mínimo 10 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="suspension-requisitos">
                  Requisitos para reanudar <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="suspension-requisitos"
                  value={requisitosReanudar}
                  onChange={(event) => setRequisitosReanudar(event.target.value)}
                  placeholder="Indica qué debe cumplir el becario para reanudar."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="suspension-inicio">
                    Fecha de inicio <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="suspension-inicio"
                    type="date"
                    value={fechaInicioSuspension}
                    onChange={(event) => setFechaInicioSuspension(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="suspension-revision">
                    Fecha de revisión
                  </label>
                  <input
                    id="suspension-revision"
                    type="date"
                    value={fechaRevisionSuspension}
                    onChange={(event) => setFechaRevisionSuspension(event.target.value)}
                    disabled={esIndefinida}
                    className={`${CLASE_CAMPO_BECA} disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]`}
                  />
                </div>
              </div>
              <label className="flex items-center gap-2 text-xs font-medium text-[#0F172A]">
                <input
                  type="checkbox"
                  checked={esIndefinida}
                  onChange={(event) => {
                    setEsIndefinida(event.target.checked);
                    if (event.target.checked) setFechaRevisionSuspension("");
                  }}
                  className="h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
                />
                Suspensión indefinida (sin fecha de revisión)
              </label>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="suspension-justificacion">
                  Justificación <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="suspension-justificacion"
                  value={justificacionSuspension}
                  onChange={(event) => setJustificacionSuspension(event.target.value)}
                  minLength={10}
                  placeholder="Justificación institucional (mínimo 10 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
            </>
          )}

          {accionModal === "reanudar" && (
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="reanudar-justificacion">
                Justificación <span className="text-[#EF4444]">*</span>
              </label>
              <textarea
                id="reanudar-justificacion"
                value={justificacionReanudar}
                onChange={(event) => setJustificacionReanudar(event.target.value)}
                minLength={10}
                placeholder="Explica el cumplimiento de los requisitos (mínimo 10 caracteres)."
                className={CLASE_AREA_BECA}
                required
              />
            </div>
          )}

          {accionModal === "revocar" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="revocar-justificacion">
                  Justificación <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="revocar-justificacion"
                  value={justificacionRevocacion}
                  onChange={(event) => setJustificacionRevocacion(event.target.value)}
                  minLength={10}
                  placeholder="Justificación de la revocación definitiva (mínimo 10 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="revocar-otp">
                    Código OTP <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="revocar-otp"
                    type="text"
                    value={codigoOtpRevocacion}
                    onChange={(event) => setCodigoOtpRevocacion(event.target.value)}
                    placeholder="Código OTP"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="revocar-autorizacion">
                    Autorización OTP <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="revocar-autorizacion"
                    type="text"
                    value={autorizacionOtpRevocacion}
                    onChange={(event) => setAutorizacionOtpRevocacion(event.target.value)}
                    placeholder="UUID de autorización OTP"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La revocación definitiva requiere un código OTP y su identificador de autorización.
                Ambos deben haber sido emitidos por la plataforma institucional para esta operación.
              </p>
            </>
          )}

          {accionModal === "cargar-compromiso" && (
            <>
              <SelectorPdfBeca
                archivo={archivoCompromiso}
                onCambiar={setArchivoCompromiso}
                label="Compromiso firmado en PDF"
                helperText="PDF de hasta 5 MB con firma válida del compromiso."
              />
              {beca && !beca.compromiso && (
                <p className="text-[11px] leading-relaxed text-[#64748B]">
                  La beca no tiene un compromiso inicializado; el servicio rechazará la carga hasta
                  que el compromiso esté generado.
                </p>
              )}
            </>
          )}

          {accionModal === "revisar-compromiso" && (
            <>
              {compromiso?.urlPdfFirmado && (
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-[#FDBA74] bg-[#FFF7ED] p-3.5">
                  <div className="min-w-0">
                    <p className="text-xs font-semibold text-[#9A3412]">
                      Documento cargado por el becario
                    </p>
                    <p className="mt-0.5 text-[11px] text-[#C2410C]">
                      Intento {compromiso.numeroIntentoCarga} · Cargado{" "}
                      {formatearFechaHora(compromiso.fechaCargaFirma)}
                    </p>
                  </div>
                  <a
                    href={compromiso.urlPdfFirmado}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex h-9 shrink-0 items-center gap-1.5 rounded-lg bg-[#EA580C] px-3.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#C2410C]"
                  >
                    <ExternalLink className="h-3.5 w-3.5" />
                    Abrir PDF firmado
                  </a>
                </div>
              )}
              <div>
                <span className={CLASE_ETIQUETA_BECA}>Decisión</span>
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => setAprobarCompromiso(true)}
                    className={
                      aprobarCompromiso
                        ? "rounded-lg bg-[#16A34A] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Aprobar
                  </button>
                  <button
                    type="button"
                    onClick={() => setAprobarCompromiso(false)}
                    className={
                      !aprobarCompromiso
                        ? "rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Rechazar
                  </button>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="revisar-observaciones">
                  Observaciones {!aprobarCompromiso && <span className="text-[#EF4444]">*</span>}
                </label>
                <textarea
                  id="revisar-observaciones"
                  value={observacionesCompromiso}
                  onChange={(event) => {
                    setObservacionesCompromiso(event.target.value);
                    if (errorAccion) setErrorAccion(null);
                  }}
                  maxLength={1000}
                  placeholder={
                    aprobarCompromiso
                      ? "Observaciones opcionales (máximo 1000 caracteres)."
                      : "Indica las observaciones del rechazo (obligatorias)."
                  }
                  className={CLASE_AREA_BECA}
                />
                {!aprobarCompromiso && observacionesCompromiso.trim().length === 0 && (
                  <p className="mt-1 text-xs text-[#DC2626]">
                    Indica el motivo del rechazo para que el becario sepa qué corregir.
                  </p>
                )}
              </div>
            </>
          )}
        </form>
      </Modal>
    </>
  );
}
