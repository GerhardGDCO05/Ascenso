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
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import {
  consultarPostulacionesAdjudicables,
  emitirOferta,
  obtenerOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type {
  OfertaBecaDto,
  PaginaAdjudicablesDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.otorgamiento;

const OPCIONES_RESULTADO = [
  { value: "ADJUDICABLE", label: "Adjudicable" },
  { value: "EMITIDA", label: "Oferta emitida" },
  { value: "ACEPTADA", label: "Aceptada" },
  { value: "RECHAZADA", label: "Rechazada" },
];

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

export function OtorgamientoView() {
  const router = useRouter();
  const { esAdminBeca, esUsuarioExternoPortal, puedeAccederPanelBecas, cargandoSesion } =
    usePermisosBeca();

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      router.replace("/mis-becas");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaAdjudicablesDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [modalEmitirAbierto, setModalEmitirAbierto] = useState(false);
  const [postulacionId, setPostulacionId] = useState("");
  const [postulacionTocada, setPostulacionTocada] = useState(false);
  const [emitiendo, setEmitiendo] = useState(false);
  const [errorEmitir, setErrorEmitir] = useState<unknown>(null);

  const [ofertaSeleccionada, setOfertaSeleccionada] = useState<OfertaBecaDto | null>(null);
  const [cargandoOferta, setCargandoOferta] = useState(false);
  const [errorOferta, setErrorOferta] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarLista = useCallback(async () => {
    if (cargandoSesion || esUsuarioExternoPortal || !puedeAccederPanelBecas) {
      setCargandoLista(false);
      return;
    }
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarPostulacionesAdjudicables({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar postulante"]),
        programaBecaId: idFiltro(filtrosAplicados["Programa"]),
        resultado: idFiltro(filtrosAplicados["Resultado"]),
        periodoAcademicoId: idFiltro(filtrosAplicados["Periodo académico"]),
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

  const cargarOferta = useCallback(async (ofertaId: string) => {
    setCargandoOferta(true);
    setErrorOferta(null);
    try {
      const data = await obtenerOferta(ofertaId);
      setOfertaSeleccionada(data);
    } catch (err) {
      setOfertaSeleccionada(null);
      setErrorOferta(errorVisibleBeca(err));
    } finally {
      setCargandoOferta(false);
    }
  }, []);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const postulaciones = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Postulaciones adjudicables" },
        { value: "—", footer: "Flujo de otorgamiento" },
        { value: "—", footer: "Confirmación del beneficiario" },
        { value: "—", footer: "Revisión de integración" },
      ];
    }

    const adjudicables = postulaciones.filter((p) => p.adjudicable).length;
    const emitidas = postulaciones.filter((p) => Boolean(p.ofertaId)).length;
    const aceptadas = postulaciones.filter((p) => p.estadoOferta === "ACEPTADA").length;

    return [
      { value: String(adjudicables), footer: "En la página visible" },
      { value: String(emitidas), footer: "Con oferta asociada en la página" },
      { value: String(aceptadas), footer: "Ofertas aceptadas en la página" },
      { value: "—", footer: "Sin campo de error en el contrato actual" },
    ];
  }, [datos, postulaciones]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirModalEmitir(postulacionPreseleccionada = "") {
    setPostulacionId(postulacionPreseleccionada);
    setPostulacionTocada(false);
    setErrorEmitir(null);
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

  const puedeEnviarOtorgamiento = esGuidValido(postulacionId.trim()) && !emitiendo;

  async function manejarEmitir(event: FormEvent) {
    event.preventDefault();
    setPostulacionTocada(true);
    setErrorEmitir(null);

    const limpio = postulacionId.trim();
    if (!esGuidValido(limpio)) {
      return;
    }

    setEmitiendo(true);
    try {
      const resultado = await emitirOferta({ postulacionId: limpio });
      setMensajeExito(
        `Beca otorgada correctamente. Oferta ${resultado.ofertaId} · Vence ${formatearFechaHora(resultado.fechaVencimientoAceptacion)}.`,
      );
      setModalEmitirAbierto(false);
      void cargarOferta(resultado.ofertaId);
      void cargarLista();
    } catch (err) {
      setErrorEmitir(errorVisibleBeca(err));
    } finally {
      setEmitiendo(false);
    }
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar la bandeja de otorgamiento"
            : "Bandeja de postulaciones adjudicables pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes emitir una oferta ingresando el identificador de la postulación cuando el servicio esté disponible."
            : "El servicio aún no expone la consulta de postulaciones adjudicables. Puedes emitir una oferta ingresando manualmente el identificador de la postulación."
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
            ? { label: "Consultando otorgamiento...", variant: "neutral" }
            : datos
              ? { label: "Bandeja conectada", variant: "success" }
              : consultaPendiente
                ? { label: "Consulta pendiente", variant: "warning" }
                : errorLista
                  ? { label: "Error de consulta", variant: "danger" }
                  : { label: config.status, variant: config.statusVariant }
        }
        filtros={crearFiltrosDesdeConfig(
          config,
          filtros,
          (label, valor) => setFiltros((prev) => ({ ...prev, [label]: valor })),
          { Resultado: OPCIONES_RESULTADO },
        )}
        onAplicarFiltros={manejarAplicarFiltros}
        aplicandoFiltros={cargandoLista}
        onAccionPrimaria={esAdminBeca ? () => abrirModalEmitir() : undefined}
        accionPrimariaTitulo={
          esAdminBeca ? "Otorgar una beca a una postulación adjudicable" : undefined
        }
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !esAdminBeca && (
              <AvisoRolBeca mensaje="No cuentas con permisos para realizar acciones de otorgamiento en esta sección." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={postulaciones.length > 0}
        paginacion={
          datos && postulaciones.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "postulaciones",
              }
            : undefined
        }
        descripcionTabla="Postulaciones adjudicables y emisión de ofertas"
        despuesTabla={
          <div className="space-y-4">
            {(cargandoOferta || errorOferta || ofertaSeleccionada) && (
              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
                <div className="flex items-center justify-between gap-2">
                  <div>
                    <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                      Oferta de beca
                    </h2>
                    <p className="mt-0.5 text-xs text-[#64748B]">
                      Consulta el detalle de la oferta emitida o seleccionada.
                    </p>
                  </div>
                  {ofertaSeleccionada && (
                    <Badge variant={varianteEstado(ofertaSeleccionada.estado)} dot>
                      {etiquetaCodigo(ofertaSeleccionada.estado)}
                    </Badge>
                  )}
                </div>

                {cargandoOferta && (
                  <div className="mt-4 flex items-center gap-2 text-xs text-[#64748B]">
                    <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
                    Consultando oferta...
                  </div>
                )}
                {Boolean(errorOferta) && (
                  <ProblemAlert
                    error={errorOferta}
                    onDismiss={() => setErrorOferta(null)}
                    className="mt-4"
                  />
                )}
                {ofertaSeleccionada && !cargandoOferta && (
                  <div className="mt-4 space-y-4">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <p className="font-mono text-[11px] text-[#64748B]">
                        {ofertaSeleccionada.ofertaId}
                      </p>
                      {ofertaSeleccionada.urlCartaPdf && (
                        <a
                          href={ofertaSeleccionada.urlCartaPdf}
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
                      <DatoResumenBeca label="Programa">
                        {ofertaSeleccionada.nombrePrograma ??
                          truncarGuid(ofertaSeleccionada.programaBecaId)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Beca">
                        <span className="font-mono">{truncarGuid(ofertaSeleccionada.becaId)}</span>
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Monto por periodo">
                        {formatearMonedaUsd(ofertaSeleccionada.montoOfertaPorPeriodo)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Vencimiento">
                        {formatearFechaHora(ofertaSeleccionada.fechaVencimientoAceptacion)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Postulación">
                        <span className="font-mono">
                          {truncarGuid(ofertaSeleccionada.postulacionId)}
                        </span>
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Periodo académico">
                        <span className="font-mono">
                          {truncarGuid(ofertaSeleccionada.periodoAcademicoId)}
                        </span>
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Duración">
                        {ofertaSeleccionada.duracionPeriodos} periodos
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Motivo de rechazo o anulación">
                        {textoVisibleBeca(ofertaSeleccionada.motivoRechazoOAnulacion) ?? "—"}
                      </DatoResumenBeca>
                    </div>
                  </div>
                )}
              </section>
            )}

            <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
              <div className="flex items-start gap-2.5">
                <Search className="mt-0.5 h-4 w-4 shrink-0 text-[#F97316]" />
                <div>
                  <h2 className="text-sm font-semibold text-[#0F172A]">
                    Emisión manual por postulación
                  </h2>
                  <p className="mt-0.5 text-xs leading-relaxed text-[#64748B]">
                    Si la bandeja de postulaciones adjudicables aún no está publicada, puedes emitir
                    una oferta con el identificador de la postulación. El servicio verificará la
                    adjudicabilidad, el alcance sobre el programa y el segundo factor.
                  </p>
                </div>
              </div>
            </section>
          </div>
        }
      >
        {postulaciones.map((item) => (
          <tr key={item.postulacionId} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-mono text-[11px] text-[#0F172A]">
                {truncarGuid(item.postulanteEstudianteId ?? item.postulacionId)}
              </div>
              <div
                className="font-mono text-[10px] text-[#64748B]"
                title={item.postulacionId}
              >
                Postulación {truncarGuid(item.postulacionId)}
              </div>
            </td>
            <td className="px-4 py-3">
              <div className="font-mono text-[11px]">
                {item.programaBecaId ? truncarGuid(item.programaBecaId) : "—"}
              </div>
              {item.periodoCodigo && (
                <div className="text-[10px] text-[#64748B]">{item.periodoCodigo}</div>
              )}
            </td>
            <td className="px-4 py-3">
              <Badge variant={item.adjudicable ? "success" : "warning"} dot>
                {item.adjudicable ? "Adjudicable" : "No adjudicable"}
              </Badge>
              {item.motivoNoAdjudicable && (
                <p className="mt-1 max-w-[220px] text-[10px] text-[#64748B]">
                  {textoVisibleBeca(item.motivoNoAdjudicable)}
                </p>
              )}
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
              {item.ofertaId ? truncarGuid(item.ofertaId) : "—"}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {item.estadoOferta ? (
                <Badge variant={varianteEstado(item.estadoOferta)} dot>
                  {etiquetaCodigo(item.estadoOferta)}
                </Badge>
              ) : (
                <span className="text-[#64748B]">Sin oferta</span>
              )}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {item.ofertaId ? (
                <button
                  type="button"
                  onClick={() => void cargarOferta(item.ofertaId as string)}
                  className={CLASE_BOTON_SECUNDARIO}
                >
                  Ver oferta
                </button>
              ) : item.adjudicable && esAdminBeca ? (
                <button
                  type="button"
                  onClick={() => abrirModalEmitir(item.postulacionId)}
                  title="Otorgar beca para esta postulación"
                  className={CLASE_BOTON_SECUNDARIO}
                >
                  Otorgar beca
                </button>
              ) : (
                <span className="text-[#94A3B8]">—</span>
              )}
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={modalEmitirAbierto}
        onClose={() => {
          if (!emitiendo) setModalEmitirAbierto(false);
        }}
        title="Otorgar beca"
        subtitle="Ingresa la postulación adjudicable para emitir la carta de otorgamiento."
        eyebrow="Otorgamiento"
        maxWidthClass="max-w-lg"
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
                form="form-otorgamiento-emitir"
                disabled={!puedeEnviarOtorgamiento}
                className={CLASE_BOTON_PRIMARIO}
              >
                {emitiendo && <Loader2 className="h-4 w-4 animate-spin" />}
                Otorgar beca
              </button>
            </div>
          </div>
        }
      >
        <form
          id="form-otorgamiento-emitir"
          onSubmit={(event) => void manejarEmitir(event)}
          className="space-y-4"
        >
          <div>
            <label className={CLASE_ETIQUETA_BECA} htmlFor="otorgamiento-postulacion-id">
              Identificador de la postulación <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="otorgamiento-postulacion-id"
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
                Verifica que la postulación sea adjudicable antes de emitir la carta de otorgamiento.
              </p>
            )}
          </div>
        </form>
      </Modal>
    </>
  );
}
