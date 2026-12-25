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
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFechaHora,
  formatearMonedaUsd,
  obtenerDiasRestantes,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import {
  aceptarOferta,
  anularOferta,
  consultarOfertas,
  emitirOferta,
  obtenerOferta,
  rechazarOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type {
  OfertaBecaDto,
  OfertaEmitidaDto,
  PaginaOfertasDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.ofertas;

type AccionOferta = "aceptar" | "rechazar" | "anular";

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

export function OfertasView() {
  const { esAdminBeca, esPostulante, cargandoSesion } = usePermisosBeca();

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaOfertasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [ofertaIdInput, setOfertaIdInput] = useState("");
  const [oferta, setOferta] = useState<OfertaBecaDto | null>(null);
  const [buscandoOferta, setBuscandoOferta] = useState(false);
  const [errorConsultaOferta, setErrorConsultaOferta] = useState<unknown>(null);
  const [errorValidacionOferta, setErrorValidacionOferta] = useState<string | null>(null);

  const [modalEmitirAbierto, setModalEmitirAbierto] = useState(false);
  const [postulacionId, setPostulacionId] = useState("");
  const [postulacionTocada, setPostulacionTocada] = useState(false);
  const [emitiendo, setEmitiendo] = useState(false);
  const [errorEmitir, setErrorEmitir] = useState<unknown>(null);
  const [ultimaOfertaEmitida, setUltimaOfertaEmitida] = useState<OfertaEmitidaDto | null>(null);

  const [accionModal, setAccionModal] = useState<AccionOferta | null>(null);
  const [motivoRechazo, setMotivoRechazo] = useState("");
  const [justificacionAnulacion, setJustificacionAnulacion] = useState("");
  const [justificacionTocada, setJustificacionTocada] = useState(false);
  const [procesandoAccion, setProcesandoAccion] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarOfertas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar oferta"]),
        programaBecaId: idFiltro(filtrosAplicados["Programa"]),
        estado: idFiltro(filtrosAplicados["Estado"]),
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

  const cargarOferta = useCallback(async (id: string) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacionOferta("Ingresa un identificador de oferta válido (UUID).");
      return;
    }

    setBuscandoOferta(true);
    setErrorValidacionOferta(null);
    setErrorConsultaOferta(null);
    try {
      const data = await obtenerOferta(limpio);
      setOferta(data);
      setOfertaIdInput(data.ofertaId);
    } catch (err) {
      setOferta(null);
      setErrorConsultaOferta(errorVisibleBeca(err));
    } finally {
      setBuscandoOferta(false);
    }
  }, []);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const ofertas = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Se habilitará con el listado de ofertas" },
        { value: "—", footer: "Respuesta del beneficiario" },
        { value: "—", footer: "Sin dato de cupos en el contrato" },
        { value: "—", footer: "Requiere seguimiento" },
      ];
    }

    const porAceptar = ofertas.filter((o) => o.estado === "PENDIENTE_RESPUESTA").length;
    const porVencer = ofertas.filter((o) => {
      if (o.estado !== "PENDIENTE_RESPUESTA") return false;
      const dias = obtenerDiasRestantes(o.fechaVencimientoAceptacion);
      return dias !== null && dias >= 0 && dias <= 7;
    }).length;

    return [
      {
        value: String(datos.totalRegistros),
        footer: "Ofertas registradas en el servicio",
      },
      {
        value: String(porAceptar),
        footer: "Pendientes en la página visible",
      },
      {
        value: "—",
        footer: "Sin dato de cupos en el contrato actual",
      },
      {
        value: String(porVencer),
        footer: "Vencen en 7 días (página visible)",
      },
    ];
  }, [datos, ofertas]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirModalEmitir() {
    setPostulacionId("");
    setPostulacionTocada(false);
    setErrorEmitir(null);
    setUltimaOfertaEmitida(null);
    setModalEmitirAbierto(true);
  }

  const errorPostulacionEnVivo = useMemo(() => {
    const limpio = postulacionId.trim();
    if (!limpio) {
      return postulacionTocada ? "Ingresa el identificador de la postulación." : null;
    }
    return esGuidValido(limpio)
      ? null
      : "El identificador debe tener formato válido de postulación (36 caracteres con guiones).";
  }, [postulacionId, postulacionTocada]);

  const errorJustificacionEnVivo = useMemo(() => {
    if (accionModal !== "anular") return null;
    const limpio = justificacionAnulacion.trim();
    if (!limpio) {
      return justificacionTocada ? "La justificación es obligatoria." : null;
    }
    if (limpio.length < 10) {
      return `Faltan ${10 - limpio.length} caracteres para completar el mínimo de 10.`;
    }
    if (limpio.length > 1000) {
      return "La justificación no puede superar 1000 caracteres.";
    }
    return null;
  }, [accionModal, justificacionAnulacion, justificacionTocada]);

  const errorMotivoRechazoEnVivo = useMemo(() => {
    if (accionModal !== "rechazar") return null;
    return motivoRechazo.trim().length > 1000
      ? "El motivo del rechazo no puede superar 1000 caracteres."
      : null;
  }, [accionModal, motivoRechazo]);

  const puedeEnviarOferta = esGuidValido(postulacionId.trim()) && !emitiendo;

  const puedeEnviarAccion = useMemo(() => {
    if (procesandoAccion) return false;
    if (accionModal === "anular") {
      const len = justificacionAnulacion.trim().length;
      return len >= 10 && len <= 1000;
    }
    if (accionModal === "rechazar") {
      return motivoRechazo.trim().length <= 1000;
    }
    return true;
  }, [accionModal, justificacionAnulacion, motivoRechazo, procesandoAccion]);

  async function manejarEmitir(event: FormEvent) {
    event.preventDefault();
    setPostulacionTocada(true);
    setErrorEmitir(null);
    setUltimaOfertaEmitida(null);

    const limpio = postulacionId.trim();
    if (!esGuidValido(limpio)) {
      return;
    }

    setEmitiendo(true);
    try {
      const resultado = await emitirOferta({ postulacionId: limpio });
      setUltimaOfertaEmitida(resultado);
      setMensajeExito(
        `Oferta ${truncarGuid(resultado.ofertaId)} emitida. Vence el ${formatearFechaHora(resultado.fechaVencimientoAceptacion)}.`,
      );
      setModalEmitirAbierto(false);
      setOfertaIdInput(resultado.ofertaId);
      void cargarOferta(resultado.ofertaId);
      void cargarLista();
    } catch (err) {
      setErrorEmitir(errorVisibleBeca(err));
    } finally {
      setEmitiendo(false);
    }
  }

  function abrirAccion(tipo: AccionOferta) {
    if (!oferta) return;
    setAccionModal(tipo);
    setMotivoRechazo("");
    setJustificacionAnulacion("");
    setJustificacionTocada(false);
    setErrorAccion(null);
  }

  async function manejarAccionOferta(event: FormEvent) {
    event.preventDefault();
    if (!oferta || !accionModal) return;
    setErrorAccion(null);
    setProcesandoAccion(true);

    try {
      if (accionModal === "aceptar") {
        const respuesta = await aceptarOferta(oferta.ofertaId);
        setMensajeExito(
          `Oferta aceptada. Estado de la beca: ${etiquetaCodigo(respuesta.estadoBeca)}.`,
        );
      } else if (accionModal === "rechazar") {
        if (motivoRechazo.trim().length > 1000) {
          throw new Error("El motivo del rechazo no puede superar 1000 caracteres.");
        }
        await rechazarOferta(oferta.ofertaId, { motivo: motivoRechazo.trim() || null });
        setMensajeExito("Oferta rechazada correctamente.");
      } else {
        const justificacion = justificacionAnulacion.trim();
        if (justificacion.length < 10 || justificacion.length > 1000) {
          throw new Error("La justificación debe tener entre 10 y 1000 caracteres.");
        }
        await anularOferta(oferta.ofertaId, { justificacion });
        setMensajeExito("Oferta anulada por coordinación.");
      }

      setAccionModal(null);
      await cargarOferta(oferta.ofertaId);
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
            ? "No se pudo consultar el listado de ofertas"
            : "Listado general de ofertas pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes consultar una oferta por identificador o emitir una nueva cuando el servicio esté disponible."
            : "El servicio aún no expone el listado paginado de ofertas. Mientras tanto, consulta una oferta por identificador o emite una nueva desde su postulación."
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
            ? { label: "Consultando ofertas...", variant: "neutral" }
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
        onAccionPrimaria={abrirModalEmitir}
        accionPrimariaDeshabilitada={!esAdminBeca}
        accionPrimariaTitulo={
          esAdminBeca
            ? "Emitir una oferta para una postulación adjudicable"
            : !cargandoSesion
              ? "Requiere rol de coordinación o dirección"
              : undefined
        }
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {ultimaOfertaEmitida && (
              <AvisoExitoBeca
                mensaje={`Oferta emitida: ${ultimaOfertaEmitida.ofertaId} · Beca ${ultimaOfertaEmitida.becaId}`}
                onCerrar={() => setUltimaOfertaEmitida(null)}
              />
            )}
            {!cargandoSesion && !esAdminBeca && !esPostulante && (
              <AvisoRolBeca mensaje="Tu rol actual permite consultar ofertas. La emisión y anulación requieren coordinación o dirección; la respuesta requiere rol de postulante." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={ofertas.length > 0}
        paginacion={
          datos && ofertas.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "ofertas",
              }
            : undefined
        }
        descripcionTabla="Listado general de ofertas y consulta por identificador"
        despuesTabla={
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
              <div>
                <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                  Consulta de oferta
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Ingresa el identificador de la oferta para ver su estado, condiciones y acciones
                  disponibles.
                </p>
              </div>
              <Badge variant="neutral">Consulta directa</Badge>
            </div>

            <form
              onSubmit={(event) => {
                event.preventDefault();
                void cargarOferta(ofertaIdInput);
              }}
              className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-start"
            >
              <div className="flex-1">
                <label className={CLASE_ETIQUETA_BECA} htmlFor="oferta-id-consulta">
                  Identificador de la oferta
                </label>
                <div className="relative mt-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                  <input
                    id="oferta-id-consulta"
                    type="text"
                    value={ofertaIdInput}
                    onChange={(event) => setOfertaIdInput(event.target.value)}
                    placeholder="UUID de la oferta"
                    className={`${CLASE_CAMPO_BECA} mt-0 pl-9 font-mono`}
                  />
                </div>
                {errorValidacionOferta && (
                  <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorValidacionOferta}</p>
                )}
              </div>
              <button
                type="submit"
                disabled={buscandoOferta}
                className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
              >
                {buscandoOferta && <Loader2 className="h-4 w-4 animate-spin" />}
                Consultar oferta
              </button>
            </form>

            {Boolean(errorConsultaOferta) && (
              <ProblemAlert
                error={errorConsultaOferta}
                onDismiss={() => setErrorConsultaOferta(null)}
                className="mt-4"
              />
            )}

            {oferta && (
              <div className="mt-5 space-y-4 border-t border-[#F1F5F9] pt-4">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-base font-bold text-[#0F172A]">
                        Oferta {truncarGuid(oferta.ofertaId)}
                      </h3>
                      <Badge variant={varianteEstado(oferta.estado)} dot>
                        {etiquetaCodigo(oferta.estado)}
                      </Badge>
                    </div>
                    <p className="mt-1 font-mono text-[11px] text-[#64748B]">{oferta.ofertaId}</p>
                  </div>
                  {oferta.urlCartaPdf && (
                    <a
                      href={oferta.urlCartaPdf}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                      Ver carta de oferta
                    </a>
                  )}
                </div>

                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                  <DatoResumenBeca label="Beca">
                    <span className="font-mono">{truncarGuid(oferta.becaId)}</span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Postulación">
                    <span className="font-mono">{truncarGuid(oferta.postulacionId)}</span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Programa">
                    {oferta.nombrePrograma ?? truncarGuid(oferta.programaBecaId)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Periodo académico">
                    <span className="font-mono">{truncarGuid(oferta.periodoAcademicoId)}</span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Monto por periodo">
                    {formatearMonedaUsd(oferta.montoOfertaPorPeriodo)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Monto total estimado">
                    {formatearMonedaUsd(oferta.montoTotalEstimadoDuracion)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Duración">
                    {oferta.duracionPeriodos} periodos
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Fecha de emisión">
                    {formatearFechaHora(oferta.fechaEmision)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Vencimiento de aceptación">
                    {formatearFechaHora(oferta.fechaVencimientoAceptacion)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Fecha de respuesta">
                    {formatearFechaHora(oferta.fechaRespuesta)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Motivo de rechazo o anulación">
                    {textoVisibleBeca(oferta.motivoRechazoOAnulacion) ?? "—"}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Condiciones de permanencia">
                    Promedio mínimo {oferta.condicionesSnapshot.promedioMinimoRenovacion} · Materias
                    mínimas {oferta.condicionesSnapshot.materiasMinimasAprobadas} · Máximo
                    reprobadas {oferta.condicionesSnapshot.maximoMateriasReprobadas} · Horas de
                    servicio {oferta.condicionesSnapshot.horasServicioPorPeriodo} · Consecuencia{" "}
                    {etiquetaCodigo(oferta.condicionesSnapshot.consecuenciaIncumplimiento)}
                  </DatoResumenBeca>
                </div>

                {oferta.estado === "PENDIENTE_RESPUESTA" ? (
                  <div className="flex flex-wrap items-center gap-2 border-t border-[#F1F5F9] pt-4">
                    <button
                      type="button"
                      onClick={() => abrirAccion("aceptar")}
                      disabled={!esPostulante}
                      title={
                        esPostulante
                          ? "Aceptar la oferta y activar la beca"
                          : "Requiere rol de postulante"
                      }
                      className={CLASE_BOTON_PRIMARIO}
                    >
                      Aceptar oferta
                    </button>
                    <button
                      type="button"
                      onClick={() => abrirAccion("rechazar")}
                      disabled={!esPostulante}
                      title={
                        esPostulante
                          ? "Rechazar formalmente la oferta"
                          : "Requiere rol de postulante"
                      }
                      className={CLASE_BOTON_SECUNDARIO}
                    >
                      Rechazar oferta
                    </button>
                    <button
                      type="button"
                      onClick={() => abrirAccion("anular")}
                      disabled={!esAdminBeca}
                      title={
                        esAdminBeca
                          ? "Anular la oferta con justificación"
                          : "Requiere rol de coordinación o dirección"
                      }
                      className={`${CLASE_BOTON_PELIGRO} h-10 px-4 text-sm`}
                    >
                      Anular oferta
                    </button>
                  </div>
                ) : (
                  <p className="border-t border-[#F1F5F9] pt-4 text-xs text-[#64748B]">
                    Esta oferta ya no admite respuesta del postulante ni anulación.
                  </p>
                )}
              </div>
            )}
          </section>
        }
      >
        {ofertas.map((item) => (
          <tr key={item.ofertaId} className="hover:bg-[#F8FAFC]">
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px] text-[#0F172A]">
              {truncarGuid(item.ofertaId)}
            </td>
            <td className="px-4 py-3">
              <div className="font-medium text-[#0F172A]">
                {item.nombrePrograma ?? "Programa sin nombre"}
              </div>
              <div className="font-mono text-[10px] text-[#64748B]">
                {truncarGuid(item.programaBecaId)}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
              {truncarGuid(item.periodoAcademicoId)}
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-medium text-[#0F172A]">
              {formatearMonedaUsd(item.montoOfertaPorPeriodo)}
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
                  setOfertaIdInput(item.ofertaId);
                  void cargarOferta(item.ofertaId);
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
        open={modalEmitirAbierto}
        onClose={() => {
          if (!emitiendo) setModalEmitirAbierto(false);
        }}
        title="Nueva oferta de beca"
        subtitle="Emite una oferta para una postulación adjudicable."
        eyebrow="Ofertas de beca"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorEmitir) && (
              <ProblemAlert error={errorEmitir} onDismiss={() => setErrorEmitir(null)} />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setModalEmitirAbierto(false)}
                disabled={emitiendo}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-emitir-oferta"
                disabled={!puedeEnviarOferta}
                className={CLASE_BOTON_PRIMARIO}
              >
                {emitiendo && <Loader2 className="h-4 w-4 animate-spin" />}
                Emitir oferta
              </button>
            </div>
          </div>
        }
      >
        <form id="form-emitir-oferta" onSubmit={(event) => void manejarEmitir(event)} className="space-y-4">
          <div>
            <label className={CLASE_ETIQUETA_BECA} htmlFor="emitir-postulacion-id">
              Identificador de la postulación <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="emitir-postulacion-id"
              type="text"
              value={postulacionId}
              onChange={(event) => {
                setPostulacionId(event.target.value);
                setPostulacionTocada(true);
                if (errorEmitir) setErrorEmitir(null);
              }}
              onBlur={() => setPostulacionTocada(true)}
              placeholder="Ej. 77777777-7777-4777-8777-777777777777"
              aria-invalid={Boolean(errorPostulacionEnVivo)}
              className={`${CLASE_CAMPO_BECA} font-mono ${errorPostulacionEnVivo ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15" : ""}`}
              required
            />
            {errorPostulacionEnVivo ? (
              <p className="mt-1 text-xs text-[#DC2626]">{errorPostulacionEnVivo}</p>
            ) : (
              <p className="mt-1 text-[11px] text-[#64748B]">
                El servicio valida la adjudicabilidad y el alcance sobre el programa antes de emitir la
                oferta. La operación requiere segundo factor activo.
              </p>
            )}
          </div>
        </form>
      </Modal>

      <Modal
        open={accionModal !== null}
        onClose={() => {
          if (!procesandoAccion) setAccionModal(null);
        }}
        title={
          accionModal === "aceptar"
            ? "Aceptar oferta de beca"
            : accionModal === "rechazar"
              ? "Rechazar oferta de beca"
              : "Anular oferta de beca"
        }
        subtitle={
          oferta
            ? `Oferta ${truncarGuid(oferta.ofertaId)} · ${etiquetaCodigo(oferta.estado)}`
            : undefined
        }
        eyebrow="Respuesta de oferta"
        maxWidthClass="max-w-lg"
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
                form="form-accion-oferta"
                disabled={!puedeEnviarAccion}
                className={
                  accionModal === "anular"
                    ? "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
                    : CLASE_BOTON_PRIMARIO
                }
              >
                {procesandoAccion && <Loader2 className="h-4 w-4 animate-spin" />}
                {accionModal === "aceptar"
                  ? "Confirmar aceptación"
                  : accionModal === "rechazar"
                    ? "Confirmar rechazo"
                    : "Confirmar anulación"}
              </button>
            </div>
          </div>
        }
      >
        <form id="form-accion-oferta" onSubmit={(event) => void manejarAccionOferta(event)} className="space-y-4">
          {accionModal === "aceptar" && (
            <p className="text-sm leading-6 text-[#475569]">
              Al aceptar la oferta se activará la beca y se iniciará su ciclo de seguimiento. Esta
              acción es irreversible desde la respuesta de la oferta.
            </p>
          )}

          {accionModal === "rechazar" && (
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="motivo-rechazo">
                Motivo del rechazo
              </label>
              <textarea
                id="motivo-rechazo"
                value={motivoRechazo}
                onChange={(event) => {
                  setMotivoRechazo(event.target.value);
                  if (errorAccion) setErrorAccion(null);
                }}
                maxLength={1000}
                placeholder="Opcional. Explica brevemente el motivo del rechazo."
                aria-invalid={Boolean(errorMotivoRechazoEnVivo)}
                className={`${CLASE_AREA_BECA} ${errorMotivoRechazoEnVivo ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15" : ""}`}
              />
              {errorMotivoRechazoEnVivo ? (
                <p className="mt-1 text-xs text-[#DC2626]">{errorMotivoRechazoEnVivo}</p>
              ) : (
                <p className="mt-1 text-[11px] text-[#64748B]">
                  El motivo es opcional y no puede superar 1000 caracteres.
                </p>
              )}
            </div>
          )}

          {accionModal === "anular" && (
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="justificacion-anulacion">
                Justificación de anulación <span className="text-[#EF4444]">*</span>
              </label>
              <textarea
                id="justificacion-anulacion"
                value={justificacionAnulacion}
                onChange={(event) => {
                  setJustificacionAnulacion(event.target.value);
                  setJustificacionTocada(true);
                  if (errorAccion) setErrorAccion(null);
                }}
                onBlur={() => setJustificacionTocada(true)}
                minLength={10}
                maxLength={1000}
                required
                placeholder="Describe la razón institucional de la anulación (mínimo 10 caracteres)."
                aria-invalid={Boolean(errorJustificacionEnVivo)}
                className={`${CLASE_AREA_BECA} ${errorJustificacionEnVivo ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15" : ""}`}
              />
              {errorJustificacionEnVivo ? (
                <p className="mt-1 text-xs text-[#DC2626]">{errorJustificacionEnVivo}</p>
              ) : (
                <p className="mt-1 text-[11px] text-[#64748B]">
                  Debe tener entre 10 y 1000 caracteres. La operación requiere segundo factor activo.
                </p>
              )}
            </div>
          )}
        </form>
      </Modal>
    </>
  );
}
