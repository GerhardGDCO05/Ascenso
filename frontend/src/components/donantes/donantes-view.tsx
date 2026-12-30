"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import {
  CheckCircle2,
  Download,
  ExternalLink,
  HeartHandshake,
  History,
  Pencil,
  Plus,
  Power,
  ReceiptText,
  RefreshCw,
  Search,
  Wallet,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { DonanteModal } from "@/components/donantes/donante-modal";
import { RegistrarAporteDrawer } from "@/components/donantes/registrar-aporte-drawer";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { puedeGestionarDonantes } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import {
  consultarDonantes,
  consultarHistorialAportes,
  desactivarDonante,
  obtenerDonantePorId,
  reactivarDonante,
} from "@/lib/api/ms-prg/donantes.service";
import {
  formatearFecha,
  formatearMonedaUsd,
  formatearPorcentaje,
} from "@/lib/api/ms-prg/formatters";
import type {
  AporteDonanteDto,
  DonanteDetalleDto,
  DonanteResumenDto,
} from "@/lib/api/ms-prg/types";

const TAMANO_PAGINA = 10;

export function DonantesView() {
  const { data: session } = useSession();
  const puedeEditarDonantes = useMemo(
    () => puedeGestionarDonantes(obtenerRolesFuncionales(session?.user?.roles ?? [])),
    [session?.user?.roles],
  );
  const [items, setItems] = useState<DonanteResumenDto[]>([]);
  const [pagina, setPagina] = useState(1);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [busqueda, setBusqueda] = useState("");
  const [tipoDonante, setTipoDonante] = useState("");
  const [estadoDonante, setEstadoDonante] = useState("");
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [donanteSeleccionado, setDonanteSeleccionado] = useState<DonanteResumenDto | null>(null);
  const [aportes, setAportes] = useState<AporteDonanteDto[]>([]);
  const periodos = usePeriodosPrograma(aportes.map((a) => a.periodoAcademicoId));
  const [filtroPeriodoAporte, setFiltroPeriodoAporte] = useState("");
  const [cargandoAportes, setCargandoAportes] = useState(false);
  const [errorAportes, setErrorAportes] = useState<unknown>(null);

  const [modalAbierto, setModalAbierto] = useState(false);
  const [donanteEditar, setDonanteEditar] = useState<DonanteDetalleDto | null>(null);
  const [drawerAporteAbierto, setDrawerAporteAbierto] = useState(false);
  const [donanteParaAporte, setDonanteParaAporte] = useState<DonanteResumenDto | null>(null);
  const [accionEnCursoId, setAccionEnCursoId] = useState<string | null>(null);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarDonantes = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const resp = await consultarDonantes({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        tipoDonante: tipoDonante || undefined,
        estadoDonante: estadoDonante || undefined,
        busqueda: busqueda.trim() || undefined,
      });
      setItems(resp.items);
      setTotalRegistros(resp.totalRegistros);
      setDonanteSeleccionado((actual) => {
        if (actual && resp.items.some((d) => d.id === actual.id)) {
          return resp.items.find((d) => d.id === actual.id) ?? actual;
        }
        return resp.items[0] ?? null;
      });
    } catch (err) {
      setErrorLista(err);
    } finally {
      setCargandoLista(false);
    }
  }, [pagina, tipoDonante, estadoDonante, busqueda]);

  const cargarAportes = useCallback(async (donanteId: string, periodo: string) => {
    setCargandoAportes(true);
    setErrorAportes(null);
    try {
      const lista = await consultarHistorialAportes(donanteId, periodo.trim() || undefined);
      setAportes(lista);
    } catch (err) {
      setErrorAportes(err);
      setAportes([]);
    } finally {
      setCargandoAportes(false);
    }
  }, []);

  useEffect(() => {
    void cargarDonantes();
  }, [cargarDonantes]);

  useEffect(() => {
    if (!donanteSeleccionado) {
      setAportes([]);
      return;
    }
    void cargarAportes(donanteSeleccionado.id, filtroPeriodoAporte);
  }, [donanteSeleccionado, filtroPeriodoAporte, cargarAportes]);

  const kpis = useMemo(() => {
    const totalHistorico = items.reduce((acc, d) => acc + d.saldoTotalHistorico, 0);
    const totalDisponible = items.reduce((acc, d) => acc + d.saldoDisponibleAsignacion, 0);
    const totalComprometido = Math.max(0, totalHistorico - totalDisponible);
    const activos = items.filter((d) => d.estadoDonante === "ACTIVO").length;
    return { totalHistorico, totalDisponible, totalComprometido, activos };
  }, [items]);

  async function abrirEdicionContacto(donanteId: string) {
    setErrorAccion(null);
    setAccionEnCursoId(donanteId);
    try {
      const detalle = await obtenerDonantePorId(donanteId);
      setDonanteEditar(detalle);
      setModalAbierto(true);
    } catch (err) {
      setErrorAccion(err);
    } finally {
      setAccionEnCursoId(null);
    }
  }

  async function alternarEstado(donante: DonanteResumenDto) {
    setErrorAccion(null);
    setMensajeExito(null);
    setAccionEnCursoId(donante.id);
    try {
      if (donante.estadoDonante === "ACTIVO") {
        await desactivarDonante(donante.id);
        setMensajeExito(`Donante ${donante.razonSocialNombre} desactivado.`);
      } else {
        await reactivarDonante(donante.id);
        setMensajeExito(`Donante ${donante.razonSocialNombre} reactivado.`);
      }
      await cargarDonantes();
    } catch (err) {
      setErrorAccion(err);
    } finally {
      setAccionEnCursoId(null);
    }
  }

  function exportarCsv() {
    descargarCsv(
      `donantes-pagina-${pagina}`,
      [
        "Razón Social",
        "Tipo",
        "Identificación Fiscal",
        "Email",
        "Estado",
        "Saldo Histórico (USD)",
        "Comprometido Derivado (USD)",
        "Disponible (USD)",
      ],
      items.map((d) => [
        d.razonSocialNombre,
        d.tipoDonante,
        d.identificacionFiscal,
        d.email,
        d.estadoDonante,
        d.saldoTotalHistorico.toFixed(2),
        Math.max(0, d.saldoTotalHistorico - d.saldoDisponibleAsignacion).toFixed(2),
        d.saldoDisponibleAsignacion.toFixed(2),
      ]),
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Donantes y Aportes</Badge>
            <span className="text-xs text-[#64748B]">Fondo institucional y aportes</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Gestión de Donantes y Aportes Financieros
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Registro de aportantes, liquidez disponible y respaldo documental inmutable.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5 shrink-0">
          <button
            type="button"
            onClick={exportarCsv}
            disabled={items.length === 0}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
          >
            <Download className="h-4 w-4 text-[#475569]" />
            <span>Exportar CSV</span>
          </button>
          {puedeEditarDonantes && (
            <button
              type="button"
              onClick={() => {
                setDonanteEditar(null);
                setModalAbierto(true);
              }}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
            >
              <Plus className="h-4 w-4" />
              <span>Registrar donante</span>
            </button>
          )}
        </div>
      </div>

      {mensajeExito && (
        <div className="flex items-center justify-between gap-2 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-2.5 text-xs font-medium text-[#166534]">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            {mensajeExito}
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="font-semibold underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />

      <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
        <KpiCard
          label="Saldo Total Histórico"
          value={formatearMonedaUsd(kpis.totalHistorico)}
          unit="USD"
          accentColor="amber"
          icon={<Wallet className="h-5 w-5 text-[#D97706]" />}
          footer={
            <span className="text-[#475569]">
              {kpis.activos} activos en la página actual ({totalRegistros} totales)
            </span>
          }
        />
        <KpiCard
          label="Comprometido en Programas (derivado)"
          value={formatearMonedaUsd(kpis.totalComprometido)}
          unit="USD"
          accentColor="orange"
          footer={
            <div className="space-y-1.5">
              <div className="h-2 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
                <div
                  className="h-full rounded-full bg-[#F97316] transition-all"
                  style={{
                    width: formatearPorcentaje(kpis.totalComprometido, kpis.totalHistorico),
                  }}
                />
              </div>
              <span className="text-[#EA580C] font-semibold">
                {formatearPorcentaje(kpis.totalComprometido, kpis.totalHistorico)} asignado (Total −
                Disponible)
              </span>
            </div>
          }
        />
        <KpiCard
          label="Saldo Disponible para Asignación"
          value={formatearMonedaUsd(kpis.totalDisponible)}
          unit="USD"
          accentColor="emerald"
          footer={
            <span className="text-[#166534] font-semibold">
              {formatearPorcentaje(kpis.totalDisponible, kpis.totalHistorico)} libre en lote visible
            </span>
          }
        />
      </div>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4 lg:flex-row lg:items-center">
          <div className="flex flex-1 flex-wrap items-center gap-2.5">
            <div className="relative min-w-[240px] flex-1 max-w-md">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="donantes-busqueda"
                name="donantes-busqueda"
                type="text"
                aria-label="Buscar donante por nombre o identificación fiscal"
                value={busqueda}
                onChange={(e) => {
                  setPagina(1);
                  setBusqueda(e.target.value);
                }}
                placeholder="Buscar por nombre o identificación fiscal..."
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none"
              />
            </div>

            <select
              id="donantes-filtro-tipo"
              name="donantes-filtro-tipo"
              value={tipoDonante}
              onChange={(e) => {
                setPagina(1);
                setTipoDonante(e.target.value);
              }}
              aria-label="Filtrar por tipo de donante"
              className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Tipo: Todos</option>
              <option value="EMPRESA">EMPRESA</option>
              <option value="ORGANIZACION">ORGANIZACION</option>
              <option value="EGRESADO_PERSONA">EGRESADO_PERSONA</option>
            </select>

            <select
              id="donantes-filtro-estado"
              name="donantes-filtro-estado"
              value={estadoDonante}
              onChange={(e) => {
                setPagina(1);
                setEstadoDonante(e.target.value);
              }}
              aria-label="Filtrar por estado de donante"
              className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Estado: Todos</option>
              <option value="ACTIVO">ACTIVO</option>
              <option value="INACTIVO">INACTIVO</option>
            </select>
          </div>

          <button
            type="button"
            onClick={() => void cargarDonantes()}
            className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
          >
            <RefreshCw className="h-4 w-4" />
            <span>Actualizar</span>
          </button>
        </div>

        <ProblemAlert error={errorLista} className="m-4" />

        {cargandoLista ? (
          <div className="space-y-3 p-6">
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
          </div>
        ) : items.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<HeartHandshake className="h-5 w-5" />}
              title="No se encontraron donantes"
              description="Ajusta los filtros de búsqueda o registra el primer donante institucional."
            />
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Donante</th>
                    <th className="px-4 py-3">Tipo</th>
                    <th className="px-4 py-3 whitespace-nowrap">ID Fiscal</th>
                    <th className="px-4 py-3 text-right whitespace-nowrap">Total Aportado</th>
                    <th className="px-4 py-3 text-right whitespace-nowrap">Comprometido</th>
                    <th className="px-4 py-3 text-right whitespace-nowrap">Disponible</th>
                    <th className="px-4 py-3 text-center">Estado</th>
                    <th className="px-4 py-3 text-right">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {items.map((d) => {
                    const comprometido = Math.max(
                      0,
                      d.saldoTotalHistorico - d.saldoDisponibleAsignacion,
                    );
                    const seleccionado = donanteSeleccionado?.id === d.id;
                    const ocupado = accionEnCursoId === d.id;
                    return (
                      <tr
                        key={d.id}
                        onClick={() => setDonanteSeleccionado(d)}
                        className={`cursor-pointer transition-colors ${
                          seleccionado ? "bg-[#FFF7ED]/70" : "hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <td className="px-4 py-3">
                          <div className="flex flex-col">
                            <span className="font-semibold text-[#0F172A]">
                              {d.razonSocialNombre}
                            </span>
                            <span className="text-xs text-[#64748B]">{d.email}</span>
                          </div>
                        </td>
                        <td className="px-4 py-3">
                          <Badge variant={d.tipoDonante === "EMPRESA" ? "info" : "neutral"}>
                            {d.tipoDonante}
                          </Badge>
                        </td>
                        <td className="px-4 py-3 font-mono text-xs text-[#475569] whitespace-nowrap">
                          {d.identificacionFiscal}
                        </td>
                        <td className="px-4 py-3 text-right font-semibold text-[#0F172A] tabular-nums whitespace-nowrap">
                          {formatearMonedaUsd(d.saldoTotalHistorico)}
                        </td>
                        <td className="px-4 py-3 text-right text-[#475569] tabular-nums whitespace-nowrap">
                          {formatearMonedaUsd(comprometido)}
                        </td>
                        <td className="px-4 py-3 text-right font-bold text-[#EA580C] tabular-nums whitespace-nowrap">
                          {formatearMonedaUsd(d.saldoDisponibleAsignacion)}
                        </td>
                        <td className="px-4 py-3 text-center">
                          <Badge
                            variant={d.estadoDonante === "ACTIVO" ? "success" : "neutral"}
                            dot
                          >
                            {d.estadoDonante}
                          </Badge>
                        </td>
                        <td
                          className="px-4 py-3 text-right"
                          onClick={(e) => e.stopPropagation()}
                        >
                          {puedeEditarDonantes ? (
                            <div className="inline-flex items-center gap-1.5">
                              <button
                                type="button"
                                disabled={d.estadoDonante !== "ACTIVO"}
                                onClick={() => {
                                  setDonanteSeleccionado(d);
                                  setDonanteParaAporte(d);
                                  setDrawerAporteAbierto(true);
                                }}
                                className="inline-flex h-8 items-center gap-1 rounded-lg bg-[#FFF7ED] px-2.5 text-xs font-semibold text-[#EA580C] border border-[#FED7AA] hover:bg-[#F97316] hover:text-white disabled:cursor-not-allowed disabled:opacity-45 transition-colors"
                              >
                                + Aporte
                              </button>
                              <button
                                type="button"
                                disabled={ocupado}
                                onClick={() => void abrirEdicionContacto(d.id)}
                                className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
                                title="Editar contacto"
                              >
                                <Pencil className="h-3.5 w-3.5" />
                              </button>
                              <button
                                type="button"
                                disabled={ocupado}
                                onClick={() => void alternarEstado(d)}
                                className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
                                title={d.estadoDonante === "ACTIVO" ? "Desactivar" : "Reactivar"}
                              >
                                <Power className="h-3.5 w-3.5" />
                              </button>
                            </div>
                          ) : (
                            <span className="text-xs text-[#94A3B8]">Solo lectura</span>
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
              totalRegistros={totalRegistros}
              onChangePagina={setPagina}
              etiquetaEntidad="donantes"
            />
          </>
        )}
      </section>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:flex-row sm:items-center">
          <div className="flex items-center gap-2.5">
            <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
              <ReceiptText className="h-4 w-4" />
            </span>
            <div>
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="font-display text-sm font-bold text-[#0F172A]">
                  Historial de Aportes Financieros
                </h2>
                {donanteSeleccionado && (
                  <span className="inline-flex items-center rounded-md border border-[#FED7AA] bg-[#FFF7ED] px-2 py-0.5 text-xs font-bold text-[#EA580C]">
                    {donanteSeleccionado.razonSocialNombre}
                  </span>
                )}
              </div>
              <p className="mt-0.5 text-xs text-[#64748B]">
                {donanteSeleccionado
                  ? "Comprobantes acreditados del donante seleccionado (haz clic en otra fila arriba para cambiar)."
                  : "Selecciona un donante en la tabla superior para ver sus aportes."}
              </p>
            </div>
          </div>

          {donanteSeleccionado && (
            <div className="flex items-center gap-2">
              <input
                id="donantes-filtro-periodo-aporte"
                name="donantes-filtro-periodo-aporte"
                type="text"
                aria-label="Filtrar historial de aportes por período académico"
                value={filtroPeriodoAporte}
                onChange={(e) => setFiltroPeriodoAporte(e.target.value)}
                placeholder="Filtrar período (ej. 2026-2)"
                className="h-9 w-48 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
              <button
                type="button"
                disabled={donanteSeleccionado.estadoDonante !== "ACTIVO"}
                onClick={() => {
                  setDonanteParaAporte(donanteSeleccionado);
                  setDrawerAporteAbierto(true);
                }}
                className="inline-flex h-9 items-center gap-1 rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:opacity-50"
              >
                <History className="h-3.5 w-3.5" />
                <span>Nuevo aporte</span>
              </button>
            </div>
          )}
        </div>

        <ProblemAlert error={errorAportes} className="m-4" />

        {!donanteSeleccionado ? (
          <div className="p-6 text-center text-xs text-[#64748B]">
            Sin donante seleccionado.
          </div>
        ) : cargandoAportes ? (
          <div className="space-y-2 p-6">
            <Skeleton className="h-8 w-full" />
            <Skeleton className="h-8 w-full" />
          </div>
        ) : aportes.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<ReceiptText className="h-5 w-5" />}
              title={`Sin aportes registrados para ${donanteSeleccionado.razonSocialNombre}`}
              description="Registra el primer aporte financiero para incrementar el saldo disponible de este donante."
            />
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead>
                <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                  <th className="px-4 py-3">Período</th>
                  <th className="px-4 py-3">Fecha Aporte</th>
                  <th className="px-4 py-3">Banco Emisor</th>
                  <th className="px-4 py-3">Referencia</th>
                  <th className="px-4 py-3 text-right">Monto (USD)</th>
                  <th className="px-4 py-3 text-center">Estado</th>
                  <th className="px-4 py-3 text-right">Comprobante</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#F1F5F9]">
                {aportes.map((a) => (
                  <tr key={a.id} className="hover:bg-[#F8FAFC]">
                    <td className="px-4 py-3 font-semibold text-[#0F172A]">
                      {nombrePeriodo(periodos, a.periodoAcademicoId)}
                    </td>
                    <td className="px-4 py-3 text-xs text-[#475569]">
                      {formatearFecha(a.fechaAporte)}
                    </td>
                    <td className="px-4 py-3 text-xs text-[#0F172A]">{a.bancoEmisor}</td>
                    <td className="px-4 py-3 font-mono text-xs text-[#475569]">
                      {a.numeroReferenciaBancaria}
                    </td>
                    <td className="px-4 py-3 text-right font-bold text-[#0F172A] tabular-nums">
                      {formatearMonedaUsd(a.montoAporte)}
                    </td>
                    <td className="px-4 py-3 text-center">
                      <Badge variant={a.estadoAporte === "CONFIRMADO" ? "success" : "warning"}>
                        {a.estadoAporte}
                      </Badge>
                    </td>
                    <td className="px-4 py-3 text-right">
                      {a.urlComprobanteFirebase ? (
                        <a
                          href={a.urlComprobanteFirebase}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 rounded-md border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1 text-xs font-semibold text-[#EA580C] hover:bg-[#FFF7ED]"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                          <span>Ver archivo</span>
                        </a>
                      ) : (
                        <span className="text-xs text-[#94A3B8]">—</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <DonanteModal
        open={modalAbierto}
        onClose={() => {
          setModalAbierto(false);
          setDonanteEditar(null);
        }}
        donanteEditar={donanteEditar}
        onSuccess={(_donante, msg) => {
          setMensajeExito(msg);
          void cargarDonantes();
        }}
      />

      <RegistrarAporteDrawer
        open={drawerAporteAbierto}
        onClose={() => setDrawerAporteAbierto(false)}
        donante={donanteParaAporte}
        onSelectDonante={(nuevo) => {
          setDonanteParaAporte(nuevo);
          setDonanteSeleccionado(nuevo);
        }}
        onSuccess={(_aporte, donanteId) => {
          setMensajeExito("Aporte registrado exitosamente. Saldos actualizados.");
          void cargarDonantes();
          void cargarAportes(donanteId, filtroPeriodoAporte);
        }}
      />
    </div>
  );
}
