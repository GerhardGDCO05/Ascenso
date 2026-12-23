"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { Loader2 } from "lucide-react";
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
  SelectorPdfBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFecha,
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
  consultarPausas,
  evaluarPausa,
  reactivarPausa,
  solicitarPausa,
} from "@/lib/api/ms-becas/pausas.service";
import type { PaginaPausasDto } from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.pausas;

type ModalPausa = "solicitar" | "evaluar" | "reactivar" | null;

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

export function PausasView() {
  const { esBecario, esCoordinador, cargandoSesion } = usePermisosBeca();

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaPausasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [modal, setModal] = useState<ModalPausa>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Solicitar pausa
  const [solicitarBecaId, setSolicitarBecaId] = useState("");
  const [tipoPausa, setTipoPausa] = useState<"PAUSA" | "APLAZAMIENTO">("PAUSA");
  const [motivo, setMotivo] = useState("");
  const [fechaInicio, setFechaInicio] = useState("");
  const [fechaFinEstimada, setFechaFinEstimada] = useState("");
  const [duracionPeriodos, setDuracionPeriodos] = useState("1");
  const [archivo, setArchivo] = useState<File | null>(null);

  // Evaluar pausa
  const [pausaIdEvaluar, setPausaIdEvaluar] = useState("");
  const [aprobarPausa, setAprobarPausa] = useState(true);
  const [justificacionDictamen, setJustificacionDictamen] = useState("");
  const [fechaRevisionObligatoria, setFechaRevisionObligatoria] = useState("");

  // Reactivar pausa
  const [pausaIdReactivar, setPausaIdReactivar] = useState("");
  const [reporteAcademicoId, setReporteAcademicoId] = useState("");
  const [justificacionReactivacion, setJustificacionReactivacion] = useState("");

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarPausas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar pausa"]),
        estado: idFiltro(filtrosAplicados["Estado"]),
        becaId: idFiltro(filtrosAplicados["Beca"]),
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

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const pausas = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Pendientes de decisión" },
        { value: "—", footer: "Estado vigente" },
        { value: "—", footer: "Retorno al ciclo activo" },
        { value: "—", footer: "Documentación asociada" },
      ];
    }

    const solicitadas = pausas.filter(
      (p) => p.estado === "SOLICITADA" || p.estado === "EN_REVISION",
    ).length;
    const pausadas = pausas.filter((p) => p.estado === "APROBADA_ACTIVA").length;
    const reactivadas = pausas.filter((p) => p.estado === "REACTIVADA").length;

    return [
      { value: String(solicitadas), footer: "Pendientes de decisión en la página" },
      { value: String(pausadas), footer: "Estado vigente en la página visible" },
      { value: String(reactivadas), footer: "Retorno al ciclo activo en la página" },
      {
        value: "—",
        footer: "Sin indicador de evidencia en el contrato actual",
      },
    ];
  }, [datos, pausas]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirSolicitar() {
    setModal("solicitar");
    setErrorAccion(null);
    setSolicitarBecaId("");
    setTipoPausa("PAUSA");
    setMotivo("");
    setFechaInicio("");
    setFechaFinEstimada("");
    setDuracionPeriodos("1");
    setArchivo(null);
  }

  function abrirEvaluar(pausaId = "") {
    setModal("evaluar");
    setErrorAccion(null);
    setPausaIdEvaluar(pausaId);
    setAprobarPausa(true);
    setJustificacionDictamen("");
    setFechaRevisionObligatoria("");
  }

  function abrirReactivar(pausaId = "") {
    setModal("reactivar");
    setErrorAccion(null);
    setPausaIdReactivar(pausaId);
    setReporteAcademicoId("");
    setJustificacionReactivacion("");
  }

  async function manejarAccion(event: FormEvent) {
    event.preventDefault();
    if (!modal) return;

    setErrorAccion(null);
    setProcesando(true);
    try {
      if (modal === "solicitar") {
        const becaId = solicitarBecaId.trim();
        const motivoLimpio = motivo.trim();
        const periodos = Number(duracionPeriodos);

        if (!esGuidValido(becaId)) {
          throw new Error("Ingresa un identificador de beca válido (UUID).");
        }
        if (motivoLimpio.length < 10) {
          throw new Error("El motivo de la pausa debe tener al menos 10 caracteres.");
        }
        if (!fechaInicio || !fechaFinEstimada) {
          throw new Error("Indica las fechas de inicio y fin estimada de la pausa.");
        }
        if (fechaFinEstimada < fechaInicio) {
          throw new Error("La fecha de fin estimada no puede ser anterior al inicio.");
        }
        if (!Number.isInteger(periodos) || periodos <= 0) {
          throw new Error("La duración en periodos debe ser un número entero mayor a cero.");
        }
        if (!archivo) {
          throw new Error("Selecciona el soporte PDF de la solicitud.");
        }
        const errorPdf = await validarPdfBeca(archivo);
        if (errorPdf) {
          throw new Error(errorPdf);
        }

        const resultado = await solicitarPausa(becaId, {
          tipoPausa,
          motivo: motivoLimpio,
          fechaInicio,
          fechaFinEstimada,
          duracionPeriodosSolicitada: periodos,
          archivo,
        });
        setMensajeExito(
          `Solicitud de pausa registrada con número ${resultado.numeroSolicitud}. Identificador: ${truncarGuid(resultado.pausaId)}.`,
        );
      } else if (modal === "evaluar") {
        const pausaId = pausaIdEvaluar.trim();
        const justificacion = justificacionDictamen.trim();
        const fechaRevision = fechaRevisionObligatoria.trim();

        if (!esGuidValido(pausaId)) {
          throw new Error("Ingresa un identificador de pausa válido (UUID).");
        }
        if (justificacion.length < 10) {
          throw new Error("El dictamen debe tener al menos 10 caracteres.");
        }
        if (aprobarPausa && !fechaRevision) {
          throw new Error("Indica la fecha de revisión obligatoria para aprobar la pausa.");
        }

        const resultado = await evaluarPausa(pausaId, {
          aprobar: aprobarPausa,
          justificacionDictamen: justificacion,
          fechaRevisionObligatoria: aprobarPausa ? fechaRevision : null,
        });
        setMensajeExito(
          `Pausa ${resultado.aprobada ? "aprobada" : "rechazada"}${
            resultado.suspensionDesembolsoId
              ? ` · Suspensión de desembolso: ${truncarGuid(resultado.suspensionDesembolsoId)}`
              : ""
          }.`,
        );
      } else {
        const pausaId = pausaIdReactivar.trim();
        const reporteId = reporteAcademicoId.trim();
        const justificacion = justificacionReactivacion.trim();

        if (!esGuidValido(pausaId)) {
          throw new Error("Ingresa un identificador de pausa válido (UUID).");
        }
        if (!esGuidValido(reporteId)) {
          throw new Error("Ingresa un identificador de reporte académico válido (UUID).");
        }
        if (!justificacion) {
          throw new Error("La justificación de la reactivación es obligatoria.");
        }

        const resultado = await reactivarPausa(pausaId, {
          reporteAcademicoId: reporteId,
          justificacion,
        });
        setMensajeExito(
          `Pausa reactivada. Suspensión de desembolso: ${truncarGuid(resultado.suspensionDesembolsoId)}.`,
        );
      }

      setModal(null);
      if (!consultaPendiente) {
        void cargarLista();
      }
    } catch (err) {
      setErrorAccion(errorVisibleBeca(err));
    } finally {
      setProcesando(false);
    }
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar el listado de pausas"
            : "Listado general de pausas pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Las solicitudes y decisiones de pausa seguirán disponibles cuando el servicio responda."
            : "El servicio aún no expone el listado general de pausas. Mientras tanto, puedes solicitar, evaluar y reactivar pausas ingresando los identificadores correspondientes."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  return (
    <>
      <BecaSectionShell
        config={config}
        kpis={kpis}
        estado={
          cargandoLista
            ? { label: "Consultando pausas...", variant: "neutral" }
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
        onAccionPrimaria={abrirSolicitar}
        accionPrimariaDeshabilitada={!esBecario}
        accionPrimariaTitulo={
          esBecario
            ? "Solicitar una pausa o aplazamiento con soporte PDF"
            : !cargandoSesion
              ? "Requiere rol de becario propietario"
              : undefined
        }
        accionesExtra={[
          {
            label: "Evaluar pausa",
            onClick: () => abrirEvaluar(),
            disabled: !esCoordinador,
            title: esCoordinador
              ? "Aprobar o rechazar una solicitud de pausa"
              : "Requiere rol de coordinación de programa",
          },
          {
            label: "Reactivar pausa",
            onClick: () => abrirReactivar(),
            disabled: !esCoordinador,
            title: esCoordinador
              ? "Reactivar una pausa con reporte académico"
              : "Requiere rol de coordinación de programa",
          },
        ]}
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !esBecario && !esCoordinador && (
              <AvisoRolBeca mensaje="La solicitud de pausa requiere rol de becario propietario; la evaluación y reactivación requieren coordinación de programa con segundo factor activo." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={pausas.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && pausas.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "pausas",
              }
            : undefined
        }
        descripcionTabla="Listado de pausas, aplazamientos y reactivaciones"
      >
        {pausas.map((item) => (
          <tr key={item.pausaId} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-semibold text-[#0F172A]">{item.numeroSolicitud}</div>
              <div className="font-mono text-[10px] text-[#64748B]">
                {truncarGuid(item.pausaId)}
              </div>
            </td>
            <td className="px-4 py-3">
              <div className="font-mono text-[11px] text-[#0F172A]">
                {item.codigoBeca ?? truncarGuid(item.becaId)}
              </div>
              {item.codigoBeca && (
                <div className="font-mono text-[10px] text-[#64748B]">
                  {truncarGuid(item.becaId)}
                </div>
              )}
            </td>
            <td className="max-w-[260px] px-4 py-3">
              <div className="font-medium text-[#0F172A]">
                {etiquetaCodigo(item.tipoPausa)}
              </div>
              <div className="truncate text-[11px] text-[#64748B]">
                {textoVisibleBeca(item.motivo)}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {formatearFecha(item.fechaInicio)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {formatearFecha(item.fechaFinEstimada)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <div className="flex flex-wrap items-center gap-1.5">
                <Badge variant={varianteEstado(item.estado)} dot>
                  {etiquetaCodigo(item.estado)}
                </Badge>
                {esCoordinador && item.estado === "SOLICITADA" && (
                  <button
                    type="button"
                    onClick={() => abrirEvaluar(item.pausaId)}
                    className={CLASE_BOTON_SECUNDARIO}
                  >
                    Evaluar
                  </button>
                )}
                {esCoordinador && item.estado === "APROBADA_ACTIVA" && (
                  <button
                    type="button"
                    onClick={() => abrirReactivar(item.pausaId)}
                    className={CLASE_BOTON_SECUNDARIO}
                  >
                    Reactivar
                  </button>
                )}
              </div>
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
          modal === "solicitar"
            ? "Solicitar pausa o aplazamiento"
            : modal === "evaluar"
              ? "Evaluar solicitud de pausa"
              : "Reactivar pausa"
        }
        subtitle={
          modal === "solicitar"
            ? "Adjunta el soporte PDF; la huella SHA-256 se calcula automáticamente."
            : modal === "evaluar"
              ? "Dictamen de coordinación con segundo factor activo"
              : "Reactivación con reporte académico de respaldo"
        }
        eyebrow="Pausas y reactivaciones"
        maxWidthClass="max-w-xl"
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
              form="form-accion-pausa"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              {modal === "solicitar"
                ? "Registrar solicitud"
                : modal === "evaluar"
                  ? "Registrar dictamen"
                  : "Reactivar pausa"}
            </button>
          </>
        }
      >
        <form
          id="form-accion-pausa"
          onSubmit={(event) => void manejarAccion(event)}
          className="space-y-4"
        >
          {Boolean(errorAccion) && (
            <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
          )}

          {modal === "solicitar" && (
            <>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-beca-id">
                    Beca <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pausa-beca-id"
                    type="text"
                    value={solicitarBecaId}
                    onChange={(event) => setSolicitarBecaId(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-tipo">
                    Tipo
                  </label>
                  <select
                    id="pausa-tipo"
                    value={tipoPausa}
                    onChange={(event) =>
                      setTipoPausa(event.target.value as "PAUSA" | "APLAZAMIENTO")
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="PAUSA">Pausa</option>
                    <option value="APLAZAMIENTO">Aplazamiento</option>
                  </select>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-motivo">
                  Motivo <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="pausa-motivo"
                  value={motivo}
                  onChange={(event) => setMotivo(event.target.value)}
                  minLength={10}
                  placeholder="Describe el motivo de la pausa (mínimo 10 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-fecha-inicio">
                    Fecha de inicio <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pausa-fecha-inicio"
                    type="date"
                    value={fechaInicio}
                    onChange={(event) => setFechaInicio(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-fecha-fin">
                    Fecha de fin estimada <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pausa-fecha-fin"
                    type="date"
                    value={fechaFinEstimada}
                    onChange={(event) => setFechaFinEstimada(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-duracion">
                  Duración en periodos académicos <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pausa-duracion"
                  type="number"
                  min={1}
                  step={1}
                  value={duracionPeriodos}
                  onChange={(event) => setDuracionPeriodos(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                  required
                />
              </div>
              <SelectorPdfBeca
                archivo={archivo}
                onCambiar={setArchivo}
                label="Soporte de la pausa"
                helperText="PDF de hasta 5 MB; el servicio valida la firma y el hash SHA-256."
              />
            </>
          )}

          {modal === "evaluar" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-evaluar-id">
                  Pausa <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pausa-evaluar-id"
                  type="text"
                  value={pausaIdEvaluar}
                  onChange={(event) => setPausaIdEvaluar(event.target.value)}
                  placeholder="UUID de la pausa"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <span className={CLASE_ETIQUETA_BECA}>Dictamen</span>
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => setAprobarPausa(true)}
                    className={
                      aprobarPausa
                        ? "rounded-lg bg-[#16A34A] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Aprobar
                  </button>
                  <button
                    type="button"
                    onClick={() => setAprobarPausa(false)}
                    className={
                      !aprobarPausa
                        ? "rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Rechazar
                  </button>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-justificacion-dictamen">
                  Justificación del dictamen <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="pausa-justificacion-dictamen"
                  value={justificacionDictamen}
                  onChange={(event) => setJustificacionDictamen(event.target.value)}
                  minLength={10}
                  placeholder="Sustenta la decisión (mínimo 10 caracteres)."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-fecha-revision">
                  Fecha de revisión obligatoria{" "}
                  {aprobarPausa && <span className="text-[#EF4444]">*</span>}
                </label>
                <input
                  id="pausa-fecha-revision"
                  type="date"
                  value={fechaRevisionObligatoria}
                  onChange={(event) => setFechaRevisionObligatoria(event.target.value)}
                  disabled={!aprobarPausa}
                  className={`${CLASE_CAMPO_BECA} disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]`}
                  required={aprobarPausa}
                />
              </div>
            </>
          )}

          {modal === "reactivar" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-reactivar-id">
                  Pausa <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pausa-reactivar-id"
                  type="text"
                  value={pausaIdReactivar}
                  onChange={(event) => setPausaIdReactivar(event.target.value)}
                  placeholder="UUID de la pausa"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-reporte-academico">
                  Reporte académico <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pausa-reporte-academico"
                  type="text"
                  value={reporteAcademicoId}
                  onChange={(event) => setReporteAcademicoId(event.target.value)}
                  placeholder="UUID del reporte académico"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pausa-justificacion-reactivacion">
                  Justificación <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="pausa-justificacion-reactivacion"
                  value={justificacionReactivacion}
                  onChange={(event) => setJustificacionReactivacion(event.target.value)}
                  placeholder="Explica las condiciones cumplidas para la reactivación."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La reactivación requiere coordinación de programa con alcance y segundo factor
                activo. El reporte académico debe existir y estar asociado a la beca.
              </p>
            </>
          )}
        </form>
      </Modal>
    </>
  );
}
