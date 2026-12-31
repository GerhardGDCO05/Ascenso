"use client";

import { contieneIdentificadorInterno } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState, type FormEvent, type ReactNode } from "react";
import {
  Archive,
  CheckCircle2,
  FileArchive,
  FileStack,
  Pencil,
  Plus,
  RefreshCw,
  SearchCheck,
  ShieldCheck,
  X,
} from "lucide-react";
import { AuditoriaSubnav } from "@/components/auditoria/auditoria-subnav";
import {
  abreviar,
  descargarBlob,
  formatearFechaHora,
  formatearMonto,
  PATRON_CODIGO_VERIFICACION,
} from "@/components/auditoria/auditoria-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  actualizarPlantillaExportacion,
  crearPlantillaExportacion,
  desactivarPlantillaExportacion,
  generarPaqueteAuditoria,
  listarPlantillasExportacion,
  obtenerConstanciaPaquete,
  parsearNetoPorMoneda,
} from "@/lib/api/ms-aud/auditoria-externa.service";
import type {
  FormatoResumenAuditoria,
  NetoMoneda,
  PaqueteAuditoriaDto,
  PlantillaExportacionDto,
  PlantillaExportacionRequest,
} from "@/lib/api/ms-aud/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import { consultarDonantes } from "@/lib/api/ms-prg/donantes.service";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import { consultarUniversidades } from "@/lib/api/ms-prg/universidades.service";

const MAXIMO_NOMBRE = 120;

interface Opcion {
  id: string;
  etiqueta: string;
}

interface Catalogos {
  periodos: Opcion[];
  programas: Opcion[];
  donantes: Opcion[];
  universidades: Opcion[];
}

const CATALOGOS_VACIOS: Catalogos = { periodos: [], programas: [], donantes: [], universidades: [] };

const FORMULARIO_VACIO: PlantillaExportacionRequest = {
  nombrePlantilla: "",
  periodosAcademicosIds: [],
  programasIds: [],
  donantesIds: [],
  universidadesIds: [],
  incluirResumenFondosDesembolsados: true,
  incluirNominasBecarios: false,
  incluirRespaldosContables: false,
  formatoPreferido: "PDF",
};

interface PaqueteGenerado {
  plantilla: string;
  nombreArchivo: string;
  codigoVerificacion: string | null;
  hashSha256: string | null;
  netoPorMoneda: NetoMoneda[];
}

/**
 * HU-36A/HU-36B (`RF-36`): plantillas de exportación para entes reguladores o auditores
 * externos y generación del paquete ZIP con sello, huellas y sumas verificadas.
 */
export function AuditoriaExternaView() {
  const [plantillas, setPlantillas] = useState<PlantillaExportacionDto[]>([]);
  const [incluirRetiradas, setIncluirRetiradas] = useState(false);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [catalogos, setCatalogos] = useState<Catalogos>(CATALOGOS_VACIOS);

  const [modalAbierto, setModalAbierto] = useState(false);
  const [editando, setEditando] = useState<PlantillaExportacionDto | null>(null);
  const [formulario, setFormulario] = useState<PlantillaExportacionRequest>(FORMULARIO_VACIO);
  const [guardando, setGuardando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [porRetirar, setPorRetirar] = useState<PlantillaExportacionDto | null>(null);
  const [retirando, setRetirando] = useState(false);
  const [errorRetiro, setErrorRetiro] = useState<unknown>(null);

  const [generandoId, setGenerandoId] = useState<string | null>(null);
  const [errorGeneracion, setErrorGeneracion] = useState<unknown>(null);
  const [paquete, setPaquete] = useState<PaqueteGenerado | null>(null);

  useEffect(() => {
    let cancelado = false;
    void Promise.allSettled([
      listarPeriodosAcademicos(),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      consultarDonantes({ pagina: 1, tamanoPagina: 100 }),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
    ]).then(([per, prog, don, uni]) => {
      if (cancelado) return;
      setCatalogos({
        periodos: per.status === "fulfilled" ? per.value.map((p) => ({ id: p.id, etiqueta: p.nombre })) : [],
        programas:
          prog.status === "fulfilled" ? prog.value.items.map((p) => ({ id: p.id, etiqueta: `${p.codigo} · ${p.nombre}` })) : [],
        donantes: don.status === "fulfilled" ? don.value.items.map((d) => ({ id: d.id, etiqueta: d.razonSocialNombre })) : [],
        universidades: uni.status === "fulfilled" ? uni.value.items.map((u) => ({ id: u.id, etiqueta: u.nombre })) : [],
      });
    });
    return () => {
      cancelado = true;
    };
  }, []);

  const nombres = useMemo(() => {
    const mapa = new Map<string, string>();
    Object.values(catalogos).forEach((lista: Opcion[]) => lista.forEach((o) => mapa.set(o.id, o.etiqueta)));
    return mapa;
  }, [catalogos]);

  const cargar = useCallback(async () => {
    setCargando(true);
    setError(null);
    try {
      setPlantillas(await listarPlantillasExportacion(incluirRetiradas));
    } catch (e) {
      setError(e);
      setPlantillas([]);
    } finally {
      setCargando(false);
    }
  }, [incluirRetiradas]);

  useEffect(() => {
    void cargar();
  }, [cargar]);

  const activas = plantillas.filter((p) => p.activa);
  const errorValidacion = validar(formulario);

  function abrirNueva() {
    setEditando(null);
    setFormulario(FORMULARIO_VACIO);
    setErrorModal(null);
    setModalAbierto(true);
  }

  function abrirEdicion(plantilla: PlantillaExportacionDto) {
    setEditando(plantilla);
    setFormulario({
      nombrePlantilla: plantilla.nombrePlantilla,
      periodosAcademicosIds: plantilla.periodosAcademicosIds,
      programasIds: plantilla.programasIds,
      donantesIds: plantilla.donantesIds,
      universidadesIds: plantilla.universidadesIds,
      incluirResumenFondosDesembolsados: plantilla.incluirResumenFondosDesembolsados,
      incluirNominasBecarios: plantilla.incluirNominasBecarios,
      incluirRespaldosContables: plantilla.incluirRespaldosContables,
      formatoPreferido: plantilla.formatoPreferido.toUpperCase() === "XLSX" ? "XLSX" : "PDF",
    });
    setErrorModal(null);
    setModalAbierto(true);
  }

  async function guardar(evento: FormEvent) {
    evento.preventDefault();
    if (errorValidacion) return;
    setGuardando(true);
    setErrorModal(null);
    const payload = { ...formulario, nombrePlantilla: formulario.nombrePlantilla.trim() };
    try {
      if (editando) {
        await actualizarPlantillaExportacion(editando.id, payload);
        setMensajeExito(`Se actualizó la plantilla «${payload.nombrePlantilla}».`);
      } else {
        await crearPlantillaExportacion(payload);
        setMensajeExito(`Se creó la plantilla «${payload.nombrePlantilla}».`);
      }
      setModalAbierto(false);
      await cargar();
    } catch (e) {
      setErrorModal(e);
    } finally {
      setGuardando(false);
    }
  }

  async function confirmarRetiro() {
    if (!porRetirar) return;
    setRetirando(true);
    setErrorRetiro(null);
    try {
      await desactivarPlantillaExportacion(porRetirar.id);
      setMensajeExito(`Se retiró la plantilla «${porRetirar.nombrePlantilla}». Sus paquetes siguen siendo verificables.`);
      setPorRetirar(null);
      await cargar();
    } catch (e) {
      setErrorRetiro(e);
    } finally {
      setRetirando(false);
    }
  }

  async function generar(plantilla: PlantillaExportacionDto) {
    setGenerandoId(plantilla.id);
    setErrorGeneracion(null);
    setPaquete(null);
    try {
      const resultado = await generarPaqueteAuditoria(plantilla.id);
      const nombreArchivo = contieneIdentificadorInterno(resultado.nombreArchivo) ? "paquete-auditoria.zip" : resultado.nombreArchivo;
      descargarBlob(resultado.archivo, nombreArchivo);
      setPaquete({
        plantilla: plantilla.nombrePlantilla,
        nombreArchivo,
        codigoVerificacion: resultado.codigoVerificacion,
        hashSha256: resultado.hashSha256,
        netoPorMoneda: resultado.netoPorMoneda,
      });
    } catch (e) {
      setErrorGeneracion(e);
    } finally {
      setGenerandoId(null);
    }
  }

  function resumirFiltro(ids: string[], plural: string, femenino = false): string {
    if (ids.length === 0) return `${femenino ? "Todas las" : "Todos los"} ${plural}`;
    if (ids.length <= 2) return ids.map((id) => nombres.get(id) ?? "Registro").join(", ");
    return `${ids.length} ${plural}`;
  }

  return (
    <div className="space-y-6">
      <AuditoriaSubnav />

      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Auditoría Externa</Badge>
            <span className="text-xs text-[#64748B]">Entes reguladores y auditores</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Paquetes para Auditoría Externa
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Guarda qué información entregar a cada ente y genera el paquete con sello, huellas SHA-256 y sumas verificadas.
          </p>
        </div>
        <button
          type="button"
          onClick={abrirNueva}
          className="inline-flex h-10 shrink-0 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
        >
          <Plus className="h-4 w-4" />
          Nueva plantilla
        </button>
      </div>

      {mensajeExito && (
        <Aviso tono="exito" onCerrar={() => setMensajeExito(null)}>
          <p className="font-medium">{mensajeExito}</p>
        </Aviso>
      )}

      <ProblemAlert error={errorGeneracion} onDismiss={() => setErrorGeneracion(null)} />

      {paquete && (
        <Aviso tono="exito" onCerrar={() => setPaquete(null)}>
          <p className="font-semibold">Se descargó «{paquete.nombreArchivo}» de la plantilla «{paquete.plantilla}»</p>
          <p className="mt-0.5 text-xs">
            Código de verificación: <span className="font-mono font-semibold">{paquete.codigoVerificacion ?? "—"}</span>
            {paquete.hashSha256 && (
              <>
                {" "}· Huella: <span className="font-mono" title={paquete.hashSha256}>{abreviar(paquete.hashSha256, 12, 8)}</span>
              </>
            )}
          </p>
          {paquete.netoPorMoneda.length > 0 && (
            <p className="mt-0.5 text-xs">
              Neto desembolsado: {paquete.netoPorMoneda.map((n) => formatearMonto(n.neto, n.moneda)).join(" · ")}. Las sumas
              del resumen y de los CSV cuadran.
            </p>
          )}
        </Aviso>
      )}

      <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
        <KpiCard
          label="Plantillas activas"
          value={activas.length.toLocaleString("es-VE")}
          accentColor="orange"
          icon={<FileStack className="h-5 w-5 text-[#F97316]" />}
          footer={<span className="text-[#475569]">Listas para generar paquetes</span>}
        />
        <KpiCard
          label="Con nómina de becarios"
          value={activas.filter((p) => p.incluirNominasBecarios).length.toLocaleString("es-VE")}
          accentColor="blue"
          icon={<FileArchive className="h-5 w-5 text-[#3B82F6]" />}
          footer={<span className="text-[#475569]">Incluyen datos de becarios</span>}
        />
        <KpiCard
          label="Segundo factor"
          value="Obligatorio"
          accentColor="emerald"
          icon={<ShieldCheck className="h-5 w-5 text-[#10B981]" />}
          footer={<span className="text-[#475569]">Cada paquete exige 2FA activo</span>}
        />
      </div>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <label className="inline-flex cursor-pointer items-center gap-2 text-xs font-medium text-[#475569]">
            <input
              type="checkbox"
              checked={incluirRetiradas}
              onChange={(e) => setIncluirRetiradas(e.target.checked)}
              className="h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
            />
            Mostrar plantillas retiradas
          </label>
          <button
            type="button"
            onClick={() => void cargar()}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
          >
            <RefreshCw className="h-4 w-4" />
            Actualizar
          </button>
        </div>

        <ProblemAlert error={error} className="m-4" />

        {cargando ? (
          <div className="space-y-3 p-6">
            <Skeleton className="h-16 w-full" />
            <Skeleton className="h-16 w-full" />
          </div>
        ) : plantillas.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<FileStack className="h-5 w-5" />}
              title="Todavía no hay plantillas"
              description="Crea una plantilla con los periodos, filtros y documentos que pide el ente auditor."
              action={
                <button
                  type="button"
                  onClick={abrirNueva}
                  className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C]"
                >
                  <Plus className="h-4 w-4" /> Nueva plantilla
                </button>
              }
            />
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead>
                <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                  <th className="px-4 py-3">Plantilla</th>
                  <th className="px-4 py-3">Periodos</th>
                  <th className="px-4 py-3">Alcance</th>
                  <th className="px-4 py-3">Contenido</th>
                  <th className="px-4 py-3">Formato</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#F1F5F9]">
                {plantillas.map((p) => (
                  <tr key={p.id} className={`align-top ${p.activa ? "hover:bg-[#F8FAFC]" : "bg-[#F8FAFC]/60 text-[#94A3B8]"}`}>
                    <td className="px-4 py-3">
                      <div className="text-sm font-semibold text-[#0F172A]">{p.nombrePlantilla}</div>
                      <div className="mt-0.5 text-[11px] text-[#64748B]">
                        Modificada {formatearFechaHora(p.fechaUltimaModificacion)}
                      </div>
                      {!p.activa && (
                        <Badge variant="neutral" className="mt-1">
                          Retirada
                        </Badge>
                      )}
                    </td>
                    <td className="px-4 py-3 text-xs text-[#475569]">{resumirFiltro(p.periodosAcademicosIds, "periodos")}</td>
                    <td className="space-y-0.5 px-4 py-3 text-xs text-[#475569]">
                      <div>{resumirFiltro(p.programasIds, "programas")}</div>
                      <div>{resumirFiltro(p.donantesIds, "donantes")}</div>
                      <div>{resumirFiltro(p.universidadesIds, "universidades", true)}</div>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap gap-1">
                        {p.incluirResumenFondosDesembolsados && <Badge variant="info">Resumen de fondos</Badge>}
                        {p.incluirNominasBecarios && <Badge variant="warning">Nómina de becarios</Badge>}
                        {p.incluirRespaldosContables && <Badge variant="neutral">Respaldos contables</Badge>}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-xs font-semibold text-[#0F172A]">{p.formatoPreferido.toUpperCase()}</td>
                    <td className="px-4 py-3">
                      {p.activa && (
                        <div className="flex justify-end gap-1.5">
                          <button
                            type="button"
                            onClick={() => void generar(p)}
                            disabled={generandoId !== null}
                            className="inline-flex h-9 items-center gap-1.5 whitespace-nowrap rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
                          >
                            {generandoId === p.id ? <RefreshCw className="h-3.5 w-3.5 animate-spin" /> : <FileArchive className="h-3.5 w-3.5" />}
                            Generar paquete
                          </button>
                          <button
                            type="button"
                            onClick={() => abrirEdicion(p)}
                            aria-label={`Editar ${p.nombrePlantilla}`}
                            className="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                          >
                            <Pencil className="h-3.5 w-3.5" />
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setErrorRetiro(null);
                              setPorRetirar(p);
                            }}
                            aria-label={`Retirar ${p.nombrePlantilla}`}
                            className="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[#FECACA] bg-white text-[#B91C1C] hover:bg-[#FEF2F2]"
                          >
                            <Archive className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <VerificarPaquete nombrePeriodo={(id) => nombres.get(id)} nombrePlantilla={(id) => plantillas.find((p) => p.id === id)?.nombrePlantilla} />

      <Modal
        open={modalAbierto}
        onClose={() => setModalAbierto(false)}
        eyebrow="Auditoría externa"
        title={editando ? "Editar plantilla" : "Nueva plantilla de exportación"}
        subtitle="Si no eliges programas, donantes o universidades, el paquete los incluye todos."
        maxWidthClass="max-w-3xl"
        footer={
          <div className="flex items-center justify-between gap-3">
            <span className="text-xs font-medium text-[#B45309]">{errorValidacion}</span>
            <div className="flex gap-2">
              <button
                type="button"
                onClick={() => setModalAbierto(false)}
                className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-plantilla"
                disabled={guardando || Boolean(errorValidacion)}
                className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
              >
                {guardando && <RefreshCw className="h-4 w-4 animate-spin" />}
                {editando ? "Guardar cambios" : "Crear plantilla"}
              </button>
            </div>
          </div>
        }
      >
        <form id="form-plantilla" onSubmit={guardar} className="space-y-5">
          <ProblemAlert error={errorModal} />
          <label className="block text-xs font-semibold text-[#334155]">
            Nombre de la plantilla
            <input
              value={formulario.nombrePlantilla}
              maxLength={MAXIMO_NOMBRE}
              onChange={(e) => setFormulario({ ...formulario, nombrePlantilla: e.target.value })}
              placeholder="Ej.: Contraloría — cierre anual 2026"
              className="mt-1.5 h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </label>

          <SelectorMultiple
            titulo="Periodos académicos"
            obligatorio
            opciones={catalogos.periodos}
            seleccion={formulario.periodosAcademicosIds}
            onCambiar={(ids) => setFormulario({ ...formulario, periodosAcademicosIds: ids })}
          />
          <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
            <SelectorMultiple
              titulo="Programas"
              opciones={catalogos.programas}
              seleccion={formulario.programasIds}
              onCambiar={(ids) => setFormulario({ ...formulario, programasIds: ids })}
            />
            <SelectorMultiple
              titulo="Donantes"
              opciones={catalogos.donantes}
              seleccion={formulario.donantesIds}
              onCambiar={(ids) => setFormulario({ ...formulario, donantesIds: ids })}
            />
            <SelectorMultiple
              titulo="Universidades"
              opciones={catalogos.universidades}
              seleccion={formulario.universidadesIds}
              onCambiar={(ids) => setFormulario({ ...formulario, universidadesIds: ids })}
            />
          </div>

          <fieldset>
            <legend className="text-xs font-semibold text-[#334155]">Qué lleva el paquete</legend>
            <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
              <Casilla
                etiqueta="Resumen de fondos desembolsados"
                marcada={formulario.incluirResumenFondosDesembolsados}
                onCambiar={(v) => setFormulario({ ...formulario, incluirResumenFondosDesembolsados: v })}
              />
              <Casilla
                etiqueta="Nómina de becarios"
                marcada={formulario.incluirNominasBecarios}
                onCambiar={(v) => setFormulario({ ...formulario, incluirNominasBecarios: v })}
              />
              <Casilla
                etiqueta="Respaldos contables"
                marcada={formulario.incluirRespaldosContables}
                onCambiar={(v) => setFormulario({ ...formulario, incluirRespaldosContables: v })}
              />
            </div>
          </fieldset>

          <fieldset>
            <legend className="text-xs font-semibold text-[#334155]">Formato del resumen</legend>
            <div className="mt-2 flex gap-2">
              {(["PDF", "XLSX"] as FormatoResumenAuditoria[]).map((formato) => (
                <label
                  key={formato}
                  className={`inline-flex h-10 cursor-pointer items-center gap-2 rounded-lg border px-4 text-sm font-medium ${
                    formulario.formatoPreferido === formato
                      ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                      : "border-[#E2E8F0] bg-white text-[#475569]"
                  }`}
                >
                  <input
                    type="radio"
                    name="formato"
                    value={formato}
                    checked={formulario.formatoPreferido === formato}
                    onChange={() => setFormulario({ ...formulario, formatoPreferido: formato })}
                    className="accent-[#F97316]"
                  />
                  {formato === "PDF" ? "PDF" : "Excel"}
                </label>
              ))}
            </div>
          </fieldset>
        </form>
      </Modal>

      <Modal
        open={porRetirar !== null}
        onClose={() => setPorRetirar(null)}
        eyebrow="Retirar plantilla"
        title={porRetirar?.nombrePlantilla ?? ""}
        subtitle="Ya no se podrán generar paquetes con ella. Los paquetes ya generados siguen siendo verificables."
        footer={
          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={() => setPorRetirar(null)}
              className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarRetiro()}
              disabled={retirando}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {retirando && <RefreshCw className="h-4 w-4 animate-spin" />}
              Sí, retirar
            </button>
          </div>
        }
      >
        <ProblemAlert error={errorRetiro} />
      </Modal>
    </div>
  );
}

function validar(f: PlantillaExportacionRequest): string | null {
  if (!f.nombrePlantilla.trim()) return "Escribe un nombre.";
  if (f.periodosAcademicosIds.length === 0) return "Elige al menos un periodo.";
  if (!f.incluirResumenFondosDesembolsados && !f.incluirNominasBecarios && !f.incluirRespaldosContables) {
    return "Marca al menos un contenido.";
  }
  return null;
}

function Aviso({ tono, onCerrar, children }: { tono: "exito"; onCerrar: () => void; children: ReactNode }) {
  return (
    <div
      role="status"
      className={`flex items-start gap-3 rounded-lg border px-4 py-3 text-sm ${
        tono === "exito" ? "border-[#BBF7D0] bg-[#DCFCE7] text-[#166534]" : ""
      }`}
    >
      <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" />
      <div className="min-w-0 flex-1">{children}</div>
      <button type="button" onClick={onCerrar} aria-label="Cerrar aviso" className="rounded p-0.5 opacity-70 hover:opacity-100">
        <X className="h-4 w-4" />
      </button>
    </div>
  );
}

function Casilla({ etiqueta, marcada, onCambiar }: { etiqueta: string; marcada: boolean; onCambiar: (valor: boolean) => void }) {
  return (
    <label
      className={`flex cursor-pointer items-center gap-2 rounded-lg border px-3 py-2.5 text-xs font-medium ${
        marcada ? "border-[#FED7AA] bg-[#FFF7ED] text-[#9A3412]" : "border-[#E2E8F0] bg-white text-[#475569]"
      }`}
    >
      <input type="checkbox" checked={marcada} onChange={(e) => onCambiar(e.target.checked)} className="h-4 w-4 accent-[#F97316]" />
      {etiqueta}
    </label>
  );
}

function SelectorMultiple({
  titulo,
  opciones,
  seleccion,
  onCambiar,
  obligatorio = false,
}: {
  titulo: string;
  opciones: Opcion[];
  seleccion: string[];
  onCambiar: (ids: string[]) => void;
  obligatorio?: boolean;
}) {
  const [filtro, setFiltro] = useState("");
  const visibles = opciones.filter((o) => o.etiqueta.toLowerCase().includes(filtro.trim().toLowerCase()));
  const elegidos = new Set(seleccion);

  function alternar(id: string) {
    onCambiar(elegidos.has(id) ? seleccion.filter((s) => s !== id) : [...seleccion, id]);
  }

  return (
    <div>
      <div className="flex items-baseline justify-between gap-2">
        <span className="text-xs font-semibold text-[#334155]">
          {titulo}
          {obligatorio && <span className="text-[#DC2626]"> *</span>}
        </span>
        <span className="text-[11px] text-[#64748B]">
          {seleccion.length === 0 ? (obligatorio ? "Ninguno" : "Todos") : `${seleccion.length} elegido${seleccion.length === 1 ? "" : "s"}`}
          {seleccion.length > 0 && (
            <button type="button" onClick={() => onCambiar([])} className="ml-2 font-semibold text-[#EA580C] hover:underline">
              Limpiar
            </button>
          )}
        </span>
      </div>
      <div className="mt-1.5 overflow-hidden rounded-lg border border-[#E2E8F0]">
        {opciones.length > 6 && (
          <input
            value={filtro}
            onChange={(e) => setFiltro(e.target.value)}
            placeholder="Buscar…"
            aria-label={`Buscar en ${titulo}`}
            className="h-8 w-full border-b border-[#E2E8F0] px-3 text-xs focus:outline-none"
          />
        )}
        <ul className="max-h-36 overflow-y-auto py-1">
          {opciones.length === 0 ? (
            <li className="px-3 py-2 text-[11px] text-[#94A3B8]">Catálogo no disponible.</li>
          ) : (
            visibles.map((o) => (
              <li key={o.id}>
                <label className="flex cursor-pointer items-center gap-2 px-3 py-1.5 text-xs text-[#0F172A] hover:bg-[#F8FAFC]">
                  <input type="checkbox" checked={elegidos.has(o.id)} onChange={() => alternar(o.id)} className="h-3.5 w-3.5 accent-[#F97316]" />
                  <span className="truncate">{o.etiqueta}</span>
                </label>
              </li>
            ))
          )}
        </ul>
      </div>
    </div>
  );
}

function VerificarPaquete({
  nombrePeriodo,
  nombrePlantilla,
}: {
  nombrePeriodo: (id: string) => string | undefined;
  nombrePlantilla: (id: string) => string | undefined;
}) {
  const [codigo, setCodigo] = useState("");
  const [constancia, setConstancia] = useState<PaqueteAuditoriaDto | null>(null);
  const [verificando, setVerificando] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const codigoValido = PATRON_CODIGO_VERIFICACION.test(codigo.trim());

  async function verificar(evento: FormEvent) {
    evento.preventDefault();
    if (!codigoValido) return;
    setVerificando(true);
    setError(null);
    setConstancia(null);
    try {
      setConstancia(await obtenerConstanciaPaquete(codigo));
    } catch (e) {
      setError(e);
    } finally {
      setVerificando(false);
    }
  }

  return (
    <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
      <h2 className="flex items-center gap-2 text-sm font-semibold text-[#0F172A]">
        <SearchCheck className="h-4 w-4 text-[#F97316]" /> Verificar un paquete entregado
      </h2>
      <p className="mt-0.5 text-[11px] text-[#64748B]">
        Pega el código de verificación del manifiesto para confirmar que el paquete es auténtico.
      </p>
      <form onSubmit={verificar} className="mt-4 flex flex-col gap-2 sm:flex-row">
        <input
          value={codigo}
          onChange={(e) => setCodigo(e.target.value)}
          placeholder="Ej.: VER-01JH2K-8M4QX-7RT9V-C2NPB-6WZ3D"
          aria-label="Código de verificación del paquete"
          className="h-10 flex-1 rounded-lg border border-[#E2E8F0] px-3 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
        />
        <button
          type="submit"
          disabled={!codigoValido || verificando}
          className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
        >
          {verificando ? <RefreshCw className="h-4 w-4 animate-spin" /> : <ShieldCheck className="h-4 w-4 text-[#16A34A]" />}
          Verificar
        </button>
      </form>
      {codigo.trim() && !codigoValido && (
        <p className="mt-1.5 text-[11px] text-[#B91C1C]">Escribe el código tal como aparece en el documento (empieza por VER-).</p>
      )}
      <ProblemAlert error={error} className="mt-3" />
      {constancia && (
        <div className="mt-4 rounded-lg border border-[#BBF7D0] bg-[#F0FDF4] p-4">
          <p className="flex items-center gap-2 text-sm font-semibold text-[#166534]">
            <CheckCircle2 className="h-4 w-4" /> Paquete auténtico generado por la Fundación
          </p>
          <dl className="mt-3 grid grid-cols-1 gap-x-6 gap-y-2 text-xs sm:grid-cols-3">
            <Dato etiqueta="Plantilla" valor={nombrePlantilla(constancia.plantillaId) ?? "Plantilla registrada"} />
            <Dato
              etiqueta="Periodos"
              valor={constancia.periodosAcademicosIds.map((id) => nombrePeriodo(id) ?? "Periodo").join(", ") || "—"}
            />
            <Dato etiqueta="Generado" valor={formatearFechaHora(constancia.fechaGeneracion)} />
            <Dato etiqueta="Movimientos" valor={constancia.numeroMovimientos.toLocaleString("es-VE")} />
            <Dato etiqueta="Becarios" valor={constancia.numeroBecarios.toLocaleString("es-VE")} />
            <Dato
              etiqueta="Neto desembolsado"
              valor={
                parsearNetoPorMoneda(constancia.netoDesembolsadoPorMoneda)
                  .map((n) => formatearMonto(n.neto, n.moneda))
                  .join(" · ") || "—"
              }
            />
            <Dato etiqueta="Sumas verificadas" valor={constancia.sumatoriaDesembolsosVerificada ? "Sí, cuadran" : "No"} />
            <Dato etiqueta="2FA en la solicitud" valor={constancia.verificado2FAEnSolicitud ? "Sí" : "No"} />
            <Dato etiqueta="Formato del resumen" valor={constancia.formatoResumen.toUpperCase()} />
            <div className="sm:col-span-3">
              <dt className="text-[#64748B]">Huella SHA-256 del ZIP</dt>
              <dd className="mt-0.5 break-all font-mono text-[11px] text-[#0F172A]">{constancia.hashSha256}</dd>
            </div>
          </dl>
        </div>
      )}
    </section>
  );
}

function Dato({ etiqueta, valor }: { etiqueta: string; valor: string }) {
  return (
    <div>
      <dt className="text-[#64748B]">{etiqueta}</dt>
      <dd className="font-semibold text-[#0F172A]">{valor}</dd>
    </div>
  );
}
