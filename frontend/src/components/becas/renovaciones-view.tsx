"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { Loader2, Search } from "lucide-react";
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
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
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
} from "@/lib/api/ms-becas/http";
import {
  consultarRenovaciones,
  evaluarRenovacion,
  listarRenovacionesBeca,
  obtenerRenovacion,
  solicitarRenovacion,
} from "@/lib/api/ms-becas/renovaciones.service";
import type {
  PaginaRenovacionesDto,
  PaginadoResponse,
  SolicitudRenovacionDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.renovaciones;

type ModalRenovacion = "solicitar" | "evaluar" | null;

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

export function RenovacionesView() {
  const { esBecario, esCoordinador, esAdminBeca, cargandoSesion } = usePermisosBeca();

  // Listado transversal planificado
  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginadoResponse<SolicitudRenovacionDto> | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  // Listado real por beca
  const [becaIdInput, setBecaIdInput] = useState("");
  const [becaIdConsultada, setBecaIdConsultada] = useState<string | null>(null);
  const [paginaBeca, setPaginaBeca] = useState(1);
  const [renovacionesBeca, setRenovacionesBeca] = useState<PaginaRenovacionesDto | null>(null);
  const [cargandoBeca, setCargandoBeca] = useState(false);
  const [errorBeca, setErrorBeca] = useState<unknown>(null);
  const [errorValidacionBeca, setErrorValidacionBeca] = useState<string | null>(null);

  // Detalle por solicitud
  const [detalleAbierto, setDetalleAbierto] = useState(false);
  const [detalle, setDetalle] = useState<SolicitudRenovacionDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  // Acciones
  const [modal, setModal] = useState<ModalRenovacion>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Solicitar renovación
  const [solicitarBecaId, setSolicitarBecaId] = useState("");
  const [periodoSolicitadoId, setPeriodoSolicitadoId] = useState("");
  const [montoSolicitado, setMontoSolicitado] = useState("");

  // Evaluar renovación
  const [evaluarSolicitudId, setEvaluarSolicitudId] = useState("");
  const [aprobarRenovacion, setAprobarRenovacion] = useState(true);
  const [motivoDecision, setMotivoDecision] = useState("");

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarRenovaciones({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar beca"]),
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

  const cargarRenovacionesBeca = useCallback(async (id: string, objetivoPagina = 1) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacionBeca("Ingresa un identificador de beca válido (UUID).");
      return;
    }

    setCargandoBeca(true);
    setErrorBeca(null);
    setErrorValidacionBeca(null);
    try {
      const respuesta = await listarRenovacionesBeca(limpio, {
        pagina: objetivoPagina,
        tamano: TAMANO_PAGINA,
      });
      setBecaIdConsultada(limpio);
      setBecaIdInput(limpio);
      setPaginaBeca(respuesta.pagina || objetivoPagina);
      setRenovacionesBeca(respuesta);
    } catch (err) {
      setRenovacionesBeca(null);
      setErrorBeca(errorVisibleBeca(err));
    } finally {
      setCargandoBeca(false);
    }
  }, []);

  const abrirDetalle = useCallback(async (solicitudId: string) => {
    setDetalleAbierto(true);
    setDetalle(null);
    setErrorDetalle(null);
    setCargandoDetalle(true);
    try {
      const data = await obtenerRenovacion(solicitudId);
      setDetalle(data);
    } catch (err) {
      setErrorDetalle(errorVisibleBeca(err));
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const solicitudes = datos?.items ?? [];

  const listaKpi = datos?.items ?? renovacionesBeca?.elementos ?? null;

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!listaKpi) {
      return [
        { value: "—", footer: "Renovaciones registradas" },
        { value: "—", footer: "Pendientes de decisión" },
        { value: "—", footer: "Decisiones favorables" },
        { value: "—", footer: "Motivos registrados" },
      ];
    }

    const enCurso = listaKpi.filter((s) => s.estado === "SOLICITADA_EN_CURSO").length;
    const aprobadas = listaKpi.filter((s) => s.estado === "APROBADA").length;
    const rechazadas = listaKpi.filter((s) => s.estado === "RECHAZADA").length;

    return [
      { value: String(listaKpi.length), footer: "Renovaciones en la vista actual" },
      { value: String(enCurso), footer: "Pendientes de decisión" },
      { value: String(aprobadas), footer: "Decisiones favorables" },
      { value: String(rechazadas), footer: "Motivos registrados" },
    ];
  }, [listaKpi]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirModalSolicitar() {
    setModal("solicitar");
    setErrorAccion(null);
    setSolicitarBecaId(becaIdConsultada ?? becaIdInput.trim());
    setPeriodoSolicitadoId("");
    setMontoSolicitado("");
  }

  function abrirModalEvaluar(solicitudId = "") {
    setModal("evaluar");
    setErrorAccion(null);
    setEvaluarSolicitudId(solicitudId);
    setAprobarRenovacion(true);
    setMotivoDecision("");
  }

  async function manejarAccion(event: FormEvent) {
    event.preventDefault();
    if (!modal) return;

    setErrorAccion(null);
    setProcesando(true);
    try {
      if (modal === "solicitar") {
        const becaId = solicitarBecaId.trim();
        const periodoId = periodoSolicitadoId.trim();
        const monto = Number(montoSolicitado);

        if (!esGuidValido(becaId)) {
          throw new Error("Ingresa un identificador de beca válido (UUID).");
        }
        if (!esGuidValido(periodoId)) {
          throw new Error("Ingresa un identificador de periodo solicitado válido (UUID).");
        }
        if (!Number.isFinite(monto) || monto <= 0) {
          throw new Error("El monto solicitado debe ser un número mayor a cero.");
        }

        const resultado = await solicitarRenovacion(becaId, {
          periodoSolicitadoId: periodoId,
          montoSolicitado: monto,
        });
        setMensajeExito(
          `Solicitud de renovación registrada. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setModal(null);
        setDetalle(resultado);
        setDetalleAbierto(true);
        setErrorDetalle(null);
        await cargarRenovacionesBeca(becaId, 1);
      } else {
        const solicitudId = evaluarSolicitudId.trim();
        const motivo = motivoDecision.trim();
        if (!esGuidValido(solicitudId)) {
          throw new Error("Ingresa un identificador de solicitud de renovación válido (UUID).");
        }
        if (!motivo) {
          throw new Error("El motivo de la decisión es obligatorio.");
        }
        if (motivo.length > 1000) {
          throw new Error("El motivo de la decisión no puede superar 1000 caracteres.");
        }

        const resultado = await evaluarRenovacion(solicitudId, {
          aprobar: aprobarRenovacion,
          motivoDecision: motivo,
        });
        setMensajeExito(
          `Renovación evaluada. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setModal(null);
        if (detalle?.id === resultado.id) setDetalle(resultado);
        if (becaIdConsultada) {
          await cargarRenovacionesBeca(becaIdConsultada, paginaBeca);
        }
        if (!consultaPendiente) {
          void cargarLista();
        }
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
            ? "No se pudo consultar el listado de renovaciones"
            : "Listado general de renovaciones pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes consultar las renovaciones de una beca por identificador cuando el servicio esté disponible."
            : "El servicio aún no expone el listado transversal de renovaciones. Mientras tanto, consulta las renovaciones de una beca por identificador y evalúa solicitudes."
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
            ? { label: "Consultando renovaciones...", variant: "neutral" }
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
        onAccionPrimaria={abrirModalSolicitar}
        accionPrimariaDeshabilitada={!esBecario}
        accionPrimariaTitulo={
          esBecario
            ? "Solicitar la renovación de una beca activa"
            : !cargandoSesion
              ? "Requiere rol de becario propietario"
              : undefined
        }
        accionesExtra={[
          {
            label: "Evaluar renovación",
            onClick: () => abrirModalEvaluar(),
            disabled: !esCoordinador,
            title: esCoordinador
              ? "Registrar la decisión sobre una solicitud de renovación"
              : "Requiere rol de coordinación de programa",
          },
        ]}
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !esBecario && !esAdminBeca && (
              <AvisoRolBeca mensaje="La consulta de renovaciones requiere rol de becario propietario o coordinación con alcance sobre el programa." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={solicitudes.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && solicitudes.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "renovaciones",
              }
            : undefined
        }
        descripcionTabla="Listado transversal de renovaciones y consulta por beca"
        despuesTabla={
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
              <div>
                <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                  Renovaciones por beca
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Ingresa el identificador de la beca para consultar sus solicitudes de renovación
                  y registrar decisiones.
                </p>
              </div>
              <Badge variant="neutral">Consulta directa</Badge>
            </div>

            <form
              onSubmit={(event) => {
                event.preventDefault();
                void cargarRenovacionesBeca(becaIdInput, 1);
              }}
              className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-start"
            >
              <div className="flex-1">
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-beca-id">
                  Identificador de la beca
                </label>
                <div className="relative mt-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                  <input
                    id="renovacion-beca-id"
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
                disabled={cargandoBeca}
                className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
              >
                {cargandoBeca && <Loader2 className="h-4 w-4 animate-spin" />}
                Consultar renovaciones
              </button>
            </form>

            {Boolean(errorBeca) && (
              <ProblemAlert
                error={errorBeca}
                onDismiss={() => setErrorBeca(null)}
                className="mt-4"
              />
            )}

            {cargandoBeca && (
              <div className="mt-4 flex items-center gap-2 text-xs text-[#64748B]">
                <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
                Consultando renovaciones de la beca...
              </div>
            )}

            {renovacionesBeca && !cargandoBeca && (
              <div className="mt-5 space-y-3 border-t border-[#F1F5F9] pt-5">
                {renovacionesBeca.elementos.length === 0 ? (
                  <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                    La beca consultada no tiene solicitudes de renovación registradas.
                  </p>
                ) : (
                  <>
                    <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                      <table className="min-w-full text-left text-xs">
                        <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                          <tr>
                            <th className="px-3 py-2.5 font-bold">Solicitud</th>
                            <th className="px-3 py-2.5 font-bold">Periodo origen</th>
                            <th className="px-3 py-2.5 font-bold">Nuevo periodo</th>
                            <th className="px-3 py-2.5 font-bold">Monto solicitado</th>
                            <th className="px-3 py-2.5 font-bold">Estado</th>
                            <th className="px-3 py-2.5 font-bold">Acciones</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                          {renovacionesBeca.elementos.map((solicitud) => (
                            <tr key={solicitud.id} className="hover:bg-[#F8FAFC]">
                              <td className="px-3 py-3">
                                <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
                                  {truncarGuid(solicitud.id)}
                                </div>
                                <div className="text-[10px] text-[#64748B]">
                                  Límite: {formatearFecha(solicitud.fechaLimiteVentanaRenovacion)}
                                </div>
                              </td>
                              <td className="whitespace-nowrap px-3 py-3 font-mono text-[11px]">
                                {truncarGuid(solicitud.periodoOrigenId)}
                              </td>
                              <td className="whitespace-nowrap px-3 py-3 font-mono text-[11px]">
                                {truncarGuid(solicitud.periodoSolicitadoId)}
                              </td>
                              <td className="whitespace-nowrap px-3 py-3 font-medium text-[#0F172A]">
                                {formatearMonedaUsd(solicitud.montoSolicitado)}
                              </td>
                              <td className="whitespace-nowrap px-3 py-3">
                                <Badge variant={varianteEstado(solicitud.estado)} dot>
                                  {etiquetaCodigo(solicitud.estado)}
                                </Badge>
                              </td>
                              <td className="px-3 py-3">
                                <div className="flex flex-wrap gap-1.5">
                                  <button
                                    type="button"
                                    onClick={() => void abrirDetalle(solicitud.id)}
                                    className={CLASE_BOTON_SECUNDARIO}
                                  >
                                    Ver detalle
                                  </button>
                                  {esCoordinador && (
                                    <button
                                      type="button"
                                      onClick={() => abrirModalEvaluar(solicitud.id)}
                                      className={CLASE_BOTON_SECUNDARIO}
                                    >
                                      Evaluar
                                    </button>
                                  )}
                                </div>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                    {renovacionesBeca.total > TAMANO_PAGINA && (
                      <Pagination
                        pagina={renovacionesBeca.pagina}
                        tamanoPagina={renovacionesBeca.tamano}
                        totalRegistros={renovacionesBeca.total}
                        onChangePagina={(nueva) => {
                          if (becaIdConsultada) {
                            void cargarRenovacionesBeca(becaIdConsultada, nueva);
                          }
                        }}
                        etiquetaEntidad="renovaciones"
                      />
                    )}
                  </>
                )}
              </div>
            )}
          </section>
        }
      >
        {solicitudes.map((item) => (
          <tr key={item.id} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
                {truncarGuid(item.becaId)}
              </div>
              <div className="font-mono text-[10px] text-[#64748B]">
                {truncarGuid(item.id)}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
              {truncarGuid(item.periodoOrigenId)}
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
              {truncarGuid(item.periodoSolicitadoId)}
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-medium text-[#0F172A]">
              {formatearMonedaUsd(item.montoSolicitado)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <Badge variant={varianteEstado(item.estado)} dot>
                {etiquetaCodigo(item.estado)}
              </Badge>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <div className="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  onClick={() => void abrirDetalle(item.id)}
                  className={CLASE_BOTON_SECUNDARIO}
                >
                  Ver detalle
                </button>
                {esCoordinador && (
                  <button
                    type="button"
                    onClick={() => abrirModalEvaluar(item.id)}
                    className={CLASE_BOTON_SECUNDARIO}
                  >
                    Evaluar
                  </button>
                )}
              </div>
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={detalleAbierto}
        onClose={() => {
          if (!cargandoDetalle) setDetalleAbierto(false);
        }}
        title="Detalle de la renovación"
        subtitle={detalle ? truncarGuid(detalle.id) : undefined}
        eyebrow="Renovación de beca"
        maxWidthClass="max-w-2xl"
        footer={
          <button
            type="button"
            onClick={() => setDetalleAbierto(false)}
            className={CLASE_BOTON_SECUNDARIO}
          >
            Cerrar
          </button>
        }
      >
        {Boolean(errorDetalle) && (
          <ProblemAlert error={errorDetalle} onDismiss={() => setErrorDetalle(null)} />
        )}
        {cargandoDetalle && (
          <div className="flex items-center gap-2 text-xs text-[#64748B]">
            <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
            Consultando solicitud...
          </div>
        )}
        {detalle && !cargandoDetalle && (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center gap-2">
              <Badge variant={varianteEstado(detalle.estado)} dot>
                {etiquetaCodigo(detalle.estado)}
              </Badge>
              <span className="text-xs text-[#64748B]">
                Límite de ventana: {formatearFecha(detalle.fechaLimiteVentanaRenovacion)}
              </span>
            </div>
            <div className="grid gap-3 sm:grid-cols-2">
              <DatoResumenBeca label="Beca">
                <span className="font-mono">{detalle.becaId}</span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Solicitud">
                <span className="font-mono">{detalle.id}</span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Periodo origen">
                <span className="font-mono">{detalle.periodoOrigenId}</span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Periodo solicitado">
                <span className="font-mono">{detalle.periodoSolicitadoId}</span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Monto solicitado">
                {formatearMonedaUsd(detalle.montoSolicitado)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Monto reservado">
                {formatearMonedaUsd(detalle.montoReservadoRenovacion)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Reserva de presupuesto">
                <span className="font-mono">
                  {detalle.reservaPresupuestoId
                    ? truncarGuid(detalle.reservaPresupuestoId)
                    : "Sin reserva"}
                </span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Fecha de decisión">
                {formatearFechaHora(detalle.fechaDecision)}
              </DatoResumenBeca>
            </div>
            {detalle.motivoDecision && (
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Motivo de la decisión
                </p>
                <p className="mt-1 leading-relaxed text-[#0F172A]">
                  {textoVisibleBeca(detalle.motivoDecision)}
                </p>
              </div>
            )}
            {esCoordinador && detalle.estado === "SOLICITADA_EN_CURSO" && (
              <button
                type="button"
                onClick={() => {
                  setDetalleAbierto(false);
                  abrirModalEvaluar(detalle.id);
                }}
                className={CLASE_BOTON_PRIMARIO}
              >
                Evaluar esta solicitud
              </button>
            )}
          </div>
        )}
      </Modal>

      <Modal
        open={modal !== null}
        onClose={() => {
          if (!procesando) setModal(null);
        }}
        title={
          modal === "solicitar" ? "Iniciar renovación de beca" : "Evaluar solicitud de renovación"
        }
        subtitle={
          modal === "solicitar"
            ? "Solicitud de nuevo periodo para una beca activa"
            : "Decisión de coordinación con segundo factor activo"
        }
        eyebrow="Renovación de beca"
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
              form="form-accion-renovacion"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              {modal === "solicitar" ? "Registrar solicitud" : "Registrar decisión"}
            </button>
          </>
        }
      >
        <form
          id="form-accion-renovacion"
          onSubmit={(event) => void manejarAccion(event)}
          className="space-y-4"
        >
          {Boolean(errorAccion) && (
            <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
          )}

          {modal === "solicitar" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-solicitar-beca">
                  Beca <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="renovacion-solicitar-beca"
                  type="text"
                  value={solicitarBecaId}
                  onChange={(event) => setSolicitarBecaId(event.target.value)}
                  placeholder="UUID de la beca"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-periodo-solicitado">
                  Periodo académico solicitado <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="renovacion-periodo-solicitado"
                  type="text"
                  value={periodoSolicitadoId}
                  onChange={(event) => setPeriodoSolicitadoId(event.target.value)}
                  placeholder="UUID del periodo solicitado"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-monto-solicitado">
                  Monto solicitado <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="renovacion-monto-solicitado"
                  type="number"
                  min={0.01}
                  step="0.01"
                  value={montoSolicitado}
                  onChange={(event) => setMontoSolicitado(event.target.value)}
                  placeholder="0.00"
                  className={CLASE_CAMPO_BECA}
                  required
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La solicitud solo se admite para becas activas del becario propietario y está sujeta
                a la ventana de renovación, elegibilidad académica y disponibilidad presupuestaria.
              </p>
            </>
          )}

          {modal === "evaluar" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-evaluar-id">
                  Solicitud de renovación <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="renovacion-evaluar-id"
                  type="text"
                  value={evaluarSolicitudId}
                  onChange={(event) => setEvaluarSolicitudId(event.target.value)}
                  placeholder="UUID de la solicitud"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <span className={CLASE_ETIQUETA_BECA}>Decisión</span>
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => setAprobarRenovacion(true)}
                    className={
                      aprobarRenovacion
                        ? "rounded-lg bg-[#16A34A] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Aprobar
                  </button>
                  <button
                    type="button"
                    onClick={() => setAprobarRenovacion(false)}
                    className={
                      !aprobarRenovacion
                        ? "rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white"
                        : CLASE_BOTON_SECUNDARIO
                    }
                  >
                    Rechazar
                  </button>
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="renovacion-motivo-decision">
                  Motivo de la decisión <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="renovacion-motivo-decision"
                  value={motivoDecision}
                  onChange={(event) => setMotivoDecision(event.target.value)}
                  maxLength={1000}
                  placeholder="Sustenta la aprobación o rechazo de la renovación."
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La evaluación requiere rol de coordinación de programa con alcance y segundo factor
                activo.
              </p>
            </>
          )}
        </form>
      </Modal>
    </>
  );
}
