"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { Loader2, Search } from "lucide-react";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";
import {
  BecaSectionShell,
  crearFiltrosDesdeConfig,
  type BecaKpiValor,
} from "@/components/becas/beca-section-shell";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoPendienteContrato,
  AvisoRolBeca,
  CLASE_BOTON_PRIMARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  etiquetaCodigo,
  normalizarEstadoBeca,
  normalizarEstadoCompromiso,
  normalizarEstadoOferta,
  normalizarTipoEntidadHistorial,
  normalizarTipoCierreBeca,
  varianteEstado,
} from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFechaHora,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import { consultarHistorialBecas } from "@/lib/api/ms-becas/historial.service";
import { obtenerBeca } from "@/lib/api/ms-becas/becas.service";
import type {
  BecaDto,
  HistorialEstadoBecaDto,
  HistorialEventoDto,
  PaginaHistorialBecasDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.historial;

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function normalizarEvento(evento: HistorialEventoDto): HistorialEventoDto {
  return {
    ...evento,
    tipoEntidad: normalizarTipoEntidadHistorial(evento.tipoEntidad),
    estadoBecaAnterior: evento.estadoBecaAnterior
      ? normalizarEstadoBeca(evento.estadoBecaAnterior)
      : null,
    estadoBecaNuevo: evento.estadoBecaNuevo
      ? normalizarEstadoBeca(evento.estadoBecaNuevo)
      : null,
    estadoOfertaAnterior: evento.estadoOfertaAnterior
      ? normalizarEstadoOferta(evento.estadoOfertaAnterior)
      : null,
    estadoOfertaNuevo: evento.estadoOfertaNuevo
      ? normalizarEstadoOferta(evento.estadoOfertaNuevo)
      : null,
    estadoCompromisoAnterior: evento.estadoCompromisoAnterior
      ? normalizarEstadoCompromiso(evento.estadoCompromisoAnterior)
      : null,
    estadoCompromisoNuevo: evento.estadoCompromisoNuevo
      ? normalizarEstadoCompromiso(evento.estadoCompromisoNuevo)
      : null,
  };
}

function mapearEventoReal(beca: BecaDto, evento: HistorialEstadoBecaDto): HistorialEventoDto {
  return normalizarEvento({
    historialId: evento.historialId,
    becaId: beca.becaId,
    codigoBeca: beca.codigoBeca || null,
    tipoEntidad: evento.tipoEntidad,
    estadoBecaAnterior: evento.estadoBecaAnterior,
    estadoBecaNuevo: evento.estadoBecaNuevo,
    estadoOfertaAnterior: evento.estadoOfertaAnterior,
    estadoOfertaNuevo: evento.estadoOfertaNuevo,
    estadoCompromisoAnterior: evento.estadoCompromisoAnterior,
    estadoCompromisoNuevo: evento.estadoCompromisoNuevo,
    fechaCambio: evento.fechaCambio,
    usuarioAutorId: evento.usuarioAutorId,
    motivo: evento.motivo,
    justificacionDetallada: evento.justificacionDetallada,
    estadoTerminalIrreversible: evento.estadoTerminalIrreversible,
  });
}

function estadoPrincipalEvento(evento: HistorialEventoDto): string | null {
  return (
    evento.estadoBecaNuevo ??
    evento.estadoOfertaNuevo ??
    evento.estadoCompromisoNuevo ??
    null
  );
}

function esCambioDeEstado(evento: HistorialEventoDto): boolean {
  return Boolean(
    (evento.estadoBecaNuevo && evento.estadoBecaNuevo !== evento.estadoBecaAnterior) ||
      (evento.estadoOfertaNuevo && evento.estadoOfertaNuevo !== evento.estadoOfertaAnterior) ||
      (evento.estadoCompromisoNuevo &&
        evento.estadoCompromisoNuevo !== evento.estadoCompromisoAnterior),
  );
}

export function HistorialView() {
  const { esBecario, esAdminBeca, cargandoSesion } = usePermisosBeca();

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaHistorialBecasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [becaIdInput, setBecaIdInput] = useState("");
  const [beca, setBeca] = useState<BecaDto | null>(null);
  const [cargandoBeca, setCargandoBeca] = useState(false);
  const [errorBeca, setErrorBeca] = useState<unknown>(null);
  const [errorValidacionBeca, setErrorValidacionBeca] = useState<string | null>(null);

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarHistorialBecas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar beca"]),
        tipoEntidad: idFiltro(filtrosAplicados["Tipo de entidad"]),
        periodoAcademicoId: idFiltro(filtrosAplicados["Periodo académico"]),
      });
      setDatos({
        ...respuesta,
        items: (respuesta.items ?? []).map(normalizarEvento),
      });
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

  const cargarBeca = useCallback(async (id: string) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacionBeca("Ingresa un identificador de beca válido (UUID).");
      return;
    }

    setCargandoBeca(true);
    setErrorValidacionBeca(null);
    setErrorBeca(null);
    try {
      const data = await obtenerBeca(limpio);
      setBeca(data);
      setBecaIdInput(data.becaId);
    } catch (err) {
      setBeca(null);
      setErrorBeca(errorVisibleBeca(err));
    } finally {
      setCargandoBeca(false);
    }
  }, []);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const eventos = datos?.items ?? [];
  const eventosBeca = useMemo(
    () => (beca ? beca.historial.map((evento) => mapearEventoReal(beca, evento)) : []),
    [beca],
  );

  const eventosKpi = datos?.items ?? (beca ? eventosBeca : null);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!eventosKpi) {
      return [
        { value: "—", footer: "Línea de tiempo" },
        { value: "—", footer: "Decisiones de beca" },
        { value: "—", footer: "Transiciones registradas" },
        { value: "—", footer: "Requieren seguimiento" },
      ];
    }

    const otorgamientos = eventosKpi.filter(
      (e) => e.tipoEntidad === "OFERTA_BECA" || e.estadoBecaNuevo === "OTORGADA",
    ).length;
    const cambios = eventosKpi.filter(esCambioDeEstado).length;
    const terminales = eventosKpi.filter((e) => e.estadoTerminalIrreversible).length;

    return [
      { value: String(eventosKpi.length), footer: "Eventos en la vista actual" },
      { value: String(otorgamientos), footer: "Decisiones de beca" },
      { value: String(cambios), footer: "Transiciones registradas" },
      { value: String(terminales), footer: "Eventos terminales irreversibles" },
    ];
  }, [eventosKpi]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function renderFilaEvento(evento: HistorialEventoDto) {
    const estado = estadoPrincipalEvento(evento);
    return (
      <tr key={evento.historialId} className="hover:bg-[#F8FAFC]">
        <td className="whitespace-nowrap px-4 py-3">
          {formatearFechaHora(evento.fechaCambio)}
        </td>
        <td className="px-4 py-3">
          <div className="font-semibold text-[#0F172A]">
            {etiquetaCodigo(evento.tipoEntidad)}
          </div>
          <div className="text-[11px] text-[#64748B]">
            {evento.estadoBecaAnterior || evento.estadoOfertaAnterior || evento.estadoCompromisoAnterior
              ? `De ${etiquetaCodigo(
                  evento.estadoBecaAnterior ??
                    evento.estadoOfertaAnterior ??
                    evento.estadoCompromisoAnterior,
                )} a ${etiquetaCodigo(estado)}`
              : etiquetaCodigo(estado)}
          </div>
        </td>
        <td className="px-4 py-3">
          <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
            {evento.codigoBeca ?? truncarGuid(evento.becaId)}
          </div>
          <div className="font-mono text-[10px] text-[#64748B]">
            {truncarGuid(evento.becaId)}
          </div>
        </td>
        <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
          {truncarGuid(evento.usuarioAutorId)}
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          {estado ? (
            <Badge variant={varianteEstado(estado)} dot>
              {etiquetaCodigo(estado)}
            </Badge>
          ) : (
            <span className="text-[#94A3B8]">—</span>
          )}
        </td>
        <td className="max-w-[320px] px-4 py-3">
          <div className="font-medium text-[#0F172A]">
            {textoVisibleBeca(evento.motivo)}
          </div>
          {evento.justificacionDetallada && (
            <div className="mt-0.5 text-[11px] leading-relaxed text-[#64748B]">
              {textoVisibleBeca(evento.justificacionDetallada)}
            </div>
          )}
        </td>
      </tr>
    );
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar el historial unificado"
            : "Historial unificado pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes consultar el historial de una beca por identificador cuando el servicio esté disponible."
            : "El servicio aún no expone el historial unificado de becas. Mientras tanto, consulta el historial embebido de una beca por identificador."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  return (
    <BecaSectionShell
      config={config}
      kpis={kpis}
      estado={
        cargandoLista
          ? { label: "Consultando historial...", variant: "neutral" }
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
        !cargandoSesion && !esBecario && !esAdminBeca ? (
          <AvisoRolBeca mensaje="La consulta del historial requiere rol de becario propietario o coordinación/dirección con alcance sobre el programa." />
        ) : undefined
      }
      avisoLista={avisoLista}
      cargando={cargandoLista}
      hayRegistros={eventos.length > 0}
      mostrarEstadoVacio={!errorLista}
      paginacion={
        datos && eventos.length > 0
          ? {
              pagina: datos.pagina,
              tamanoPagina: datos.tamanoPagina,
              totalRegistros: datos.totalRegistros,
              onChangePagina: setPagina,
              etiquetaEntidad: "eventos",
            }
          : undefined
      }
      descripcionTabla="Historial unificado de eventos de becas y consulta por beca"
      despuesTabla={
        <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
            <div>
              <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                Historial de una beca
              </h2>
              <p className="mt-0.5 text-xs text-[#64748B]">
                Ingresa el identificador de la beca para consultar sus eventos y transiciones
                registradas.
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
              <label className={CLASE_ETIQUETA_BECA} htmlFor="historial-beca-id">
                Identificador de la beca
              </label>
              <div className="relative mt-1">
                <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                <input
                  id="historial-beca-id"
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
              Consultar historial
            </button>
          </form>

          {Boolean(errorBeca) && (
            <ProblemAlert
              error={errorBeca}
              onDismiss={() => setErrorBeca(null)}
              className="mt-4"
            />
          )}

          {beca && !cargandoBeca && (
            <div className="mt-5 space-y-4 border-t border-[#F1F5F9] pt-5">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <h3 className="text-base font-bold text-[#0F172A]">
                      {beca.codigoBeca || `Beca ${truncarGuid(beca.becaId)}`}
                    </h3>
                    <Badge variant={varianteEstado(normalizarEstadoBeca(beca.estado))} dot>
                      {etiquetaCodigo(normalizarEstadoBeca(beca.estado))}
                    </Badge>
                  </div>
                  <p className="mt-1 font-mono text-[11px] text-[#64748B]">{beca.becaId}</p>
                </div>
                <Badge variant="neutral">
                  {eventosBeca.length} evento{eventosBeca.length === 1 ? "" : "s"}
                </Badge>
              </div>

              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <DatoResumenBeca label="Estudiante">
                  <span className="font-mono">{truncarGuid(beca.postulanteEstudianteId)}</span>
                </DatoResumenBeca>
                <DatoResumenBeca label="Programa">
                  {beca.nombrePrograma ?? truncarGuid(beca.programaBecaId)}
                </DatoResumenBeca>
                <DatoResumenBeca label="Periodo vigente">
                  <span className="font-mono">{truncarGuid(beca.periodoVigenteActualId)}</span>
                </DatoResumenBeca>
                <DatoResumenBeca label="Tipo de cierre">
                  {beca.tipoCierre ? etiquetaCodigo(normalizarTipoCierreBeca(beca.tipoCierre)) : "—"}
                </DatoResumenBeca>
              </div>

              {eventosBeca.length === 0 ? (
                <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                  La beca consultada no tiene eventos de historial registrados.
                </p>
              ) : (
                <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                  <table className="min-w-full text-left text-xs">
                    <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                      <tr>
                        {config.columns.map((column) => (
                          <th key={column} className="whitespace-nowrap px-4 py-2.5 font-bold">
                            {column}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                      {eventosBeca.map(renderFilaEvento)}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          )}
        </section>
      }
    >
      {eventos.map(renderFilaEvento)}
    </BecaSectionShell>
  );
}
