"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useSession } from "next-auth/react";
import {
  CheckCircle2,
  Copy,
  Download,
  Lock,
  RefreshCw,
  Search,
  Shield,
  Wallet,
} from "lucide-react";
import { CierrePeriodoModal } from "@/components/presupuesto/cierre-periodo-modal";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { puedeCerrarPeriodoPresupuesto } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import {
  esGuidValido,
  formatearFechaHora,
  formatearMonedaUsd,
  formatearPorcentaje,
  truncarGuid,
} from "@/lib/api/ms-prg/formatters";
import {
  consultarMovimientosPresupuestarios,
  obtenerBalancePrograma,
} from "@/lib/api/ms-prg/presupuesto.service";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import {
  TIPOS_MOVIMIENTO_PRESUPUESTARIO,
  type BalancePresupuestarioProgramaResponse,
  type MovimientoPresupuestarioResponse,
  type ProgramaBecaResumenDto,
} from "@/lib/api/ms-prg/types";

const TAMANO_PAGINA = 15;

const ETIQUETAS_TIPO_MOVIMIENTO: Record<string, string> = {
  ASIGNACION_DONANTE: "Asignación de donante",
  REAJUSTE_DONANTE: "Reajuste de donante",
  RESERVA_CUPO: "Reserva de cupo",
  CONFIRMACION_RESERVA: "Confirmación de reserva",
  ACTIVACION_BECA: "Activación de beca",
  CONFIRMACION_DESEMBOLSO: "Confirmación de desembolso",
  LIBERACION_RESERVA: "Liberación de reserva",
  CIERRE_PERIODO: "Cierre de período",
  SUSPENSION_BECA: "Suspensión de beca",
  REANUDACION_BECA: "Reanudación de beca",
  REVOCACION_BECA: "Revocación de beca",
  EXPIRACION_RESERVA: "Expiración de reserva",
};

function etiquetaTipoMovimiento(tipo: string): string {
  return ETIQUETAS_TIPO_MOVIMIENTO[tipo] ?? tipo;
}

function badgeTipoMovimiento(tipo: string): BadgeVariant {
  switch (tipo) {
    case "ASIGNACION_DONANTE":
    case "LIBERACION_RESERVA":
      return "success";
    case "RESERVA_CUPO":
    case "CONFIRMACION_RESERVA":
    case "REAJUSTE_DONANTE":
      return "warning";
    case "CONFIRMACION_DESEMBOLSO":
    case "ACTIVACION_BECA":
      return "info";
    case "CIERRE_PERIODO":
      return "dark";
    default:
      return "neutral";
  }
}

export function PresupuestoView() {
  const { data: session } = useSession();
  const puedeEjecutarCierre = useMemo(
    () => puedeCerrarPeriodoPresupuesto(obtenerRolesFuncionales(session?.user?.roles ?? [])),
    [session?.user?.roles],
  );
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [programaId, setProgramaId] = useState("");
  const [cargandoProgramas, setCargandoProgramas] = useState(true);
  const [errorProgramas, setErrorProgramas] = useState<unknown>(null);

  const [balance, setBalance] = useState<BalancePresupuestarioProgramaResponse | null>(null);
  const [cargandoBalance, setCargandoBalance] = useState(false);
  const [errorBalance, setErrorBalance] = useState<unknown>(null);

  const [movimientos, setMovimientos] = useState<MovimientoPresupuestarioResponse[]>([]);
  const [pagina, setPagina] = useState(1);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [tipoFiltro, setTipoFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [referenciaInput, setReferenciaInput] = useState("");
  const [errorGuid, setErrorGuid] = useState<string | null>(null);
  const [cargandoMov, setCargandoMov] = useState(false);
  const [errorMov, setErrorMov] = useState<unknown>(null);

  const [modalCierreAbierto, setModalCierreAbierto] = useState(false);
  const [copiadoId, setCopiadoId] = useState<string | null>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarProgramas = useCallback(async () => {
    setCargandoProgramas(true);
    setErrorProgramas(null);
    try {
      const resp = await consultarProgramas({ pagina: 1, tamanoPagina: 100 });
      setProgramas(resp.items);
      setProgramaId((prev) => {
        if (prev && resp.items.some((p) => p.id === prev)) return prev;
        return resp.items[0]?.id ?? "";
      });
    } catch (err) {
      setErrorProgramas(err);
    } finally {
      setCargandoProgramas(false);
    }
  }, []);

  const cargarBalance = useCallback(async (id: string) => {
    setCargandoBalance(true);
    setErrorBalance(null);
    try {
      const resp = await obtenerBalancePrograma(id);
      setBalance(resp);
    } catch (err) {
      setErrorBalance(err);
      setBalance(null);
    } finally {
      setCargandoBalance(false);
    }
  }, []);

  const cargarMovimientos = useCallback(
    async (id: string) => {
      const refLimpia = referenciaInput.trim();
      if (refLimpia && !esGuidValido(refLimpia)) {
        setErrorGuid("La referencia externa debe ser un GUID válido.");
        return;
      }
      setErrorGuid(null);
      setCargandoMov(true);
      setErrorMov(null);
      try {
        const resp = await consultarMovimientosPresupuestarios(id, {
          pagina,
          tamanoPagina: TAMANO_PAGINA,
          tipoMovimiento: tipoFiltro || undefined,
          periodoAcademicoId: periodoFiltro.trim() || undefined,
          referenciaExternaId: refLimpia || undefined,
        });
        setMovimientos(resp.items);
        setTotalRegistros(resp.totalRegistros);
      } catch (err) {
        setErrorMov(err);
      } finally {
        setCargandoMov(false);
      }
    },
    [pagina, tipoFiltro, periodoFiltro, referenciaInput],
  );

  useEffect(() => {
    void cargarProgramas();
  }, [cargarProgramas]);

  useEffect(() => {
    if (!programaId) {
      setBalance(null);
      setMovimientos([]);
      return;
    }
    void cargarBalance(programaId);
  }, [programaId, cargarBalance]);

  useEffect(() => {
    if (!programaId) return;
    void cargarMovimientos(programaId);
  }, [programaId, cargarMovimientos]);

  const programaActual = programas.find((p) => p.id === programaId) ?? null;

  async function copiarTexto(texto: string, key: string) {
    try {
      await navigator.clipboard.writeText(texto);
      setCopiadoId(key);
      setTimeout(() => setCopiadoId(null), 1500);
    } catch {
      // Silencioso si clipboard no está disponible.
    }
  }

  function exportarCsv() {
    if (!balance) return;
    descargarCsv(
      `movimientos-${balance.codigo}-p${pagina}`,
      [
        "ID",
        "Fecha",
        "Tipo Movimiento",
        "Período",
        "Referencia Externa (GUID)",
        "Descripción",
        "Monto (USD)",
        "Usuario Autor (GUID)",
      ],
      movimientos.map((m) => [
        m.id,
        m.fechaMovimiento,
        m.tipoMovimiento,
        m.periodoAcademicoId,
        m.referenciaExternaId ?? "",
        m.descripcion,
        m.monto.toFixed(2),
        m.usuarioAutorId,
      ]),
    );
  }

  const ratioFondoCupo =
    balance && balance.cupoTotal > 0
      ? balance.presupuestoTotalAsignado / balance.cupoTotal
      : 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
        <div className="space-y-1.5">
          <div className="flex flex-wrap items-center gap-2.5">
            <Badge variant="primary">Control Presupuestario</Badge>
            <select
              id="presupuesto-programa-select"
              name="presupuesto-programa-select"
              value={programaId}
              disabled={cargandoProgramas || programas.length === 0}
              onChange={(e) => {
                setPagina(1);
                setProgramaId(e.target.value);
              }}
              aria-label="Seleccionar programa"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm font-semibold text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              {programas.length === 0 ? (
                <option value="">Sin programas disponibles</option>
              ) : (
                programas.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.codigo} · {p.nombre}
                  </option>
                ))
              )}
            </select>
            {balance && (
              <Badge
                variant={
                  balance.estado === "ACTIVO"
                    ? "success"
                    : balance.estado === "CERRADO"
                      ? "dark"
                      : "warning"
                }
                dot
              >
                {balance.estado}
              </Badge>
            )}
          </div>
          <p className="text-sm text-[#475569]">
            Balance financiero en tiempo real, control de cupos y bitácora inmutable de movimientos
            presupuestarios.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5 shrink-0">
          <button
            type="button"
            disabled={!programaId}
            onClick={() => {
              if (!programaId) return;
              void Promise.all([cargarBalance(programaId), cargarMovimientos(programaId)]);
            }}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            <RefreshCw className="h-4 w-4" />
            <span>Actualizar</span>
          </button>
          <button
            type="button"
            disabled={movimientos.length === 0}
            onClick={exportarCsv}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            <Download className="h-4 w-4 text-[#475569]" />
            <span>Exportar bitácora</span>
          </button>
          {puedeEjecutarCierre && (
            <button
              type="button"
              disabled={!balance || balance.estado === "CERRADO" || balance.estado === "ARCHIVADO"}
              onClick={() => setModalCierreAbierto(true)}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Lock className="h-4 w-4" />
              <span>Ejecutar cierre de período</span>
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

      <ProblemAlert error={errorProgramas} />
      <ProblemAlert error={errorBalance} />

      {cargandoBalance ? (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <Skeleton className="h-32 w-full" />
          <Skeleton className="h-32 w-full" />
          <Skeleton className="h-32 w-full" />
          <Skeleton className="h-32 w-full" />
        </div>
      ) : !balance ? (
        <EmptyState
          icon={<Wallet className="h-5 w-5" />}
          title="Sin balance disponible"
          description="Selecciona o crea un programa de becas para visualizar su control presupuestario."
        />
      ) : (
        <>
          <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard
              label="Presupuesto Total Asignado"
              value={formatearMonedaUsd(balance.presupuestoTotalAsignado)}
              unit="USD"
              accentColor="slate"
              footer={
                <span className="text-[#475569]">
                  Última actualización: {formatearFechaHora(balance.fechaUltimaModificacion)}
                </span>
              }
            />
            <KpiCard
              label="Presupuesto Reservado"
              value={formatearMonedaUsd(balance.presupuestoReservado)}
              unit="USD"
              accentColor="amber"
              footer={
                <span className="text-[#92400E]">
                  {formatearPorcentaje(
                    balance.presupuestoReservado,
                    balance.presupuestoTotalAsignado,
                  )}{" "}
                  · Incluye fondos reservados en el total comprometido
                </span>
              }
            />
            <KpiCard
              label="Presupuesto Ejecutado"
              value={formatearMonedaUsd(balance.presupuestoEjecutado)}
              unit="USD"
              accentColor="blue"
              footer={
                <span className="font-semibold text-[#1E40AF]">
                  {formatearPorcentaje(
                    balance.presupuestoEjecutado,
                    balance.presupuestoTotalAsignado,
                  )}{" "}
                  ejecutado del total asignado
                </span>
              }
            />
            <KpiCard
              label="Presupuesto Disponible"
              value={formatearMonedaUsd(balance.presupuestoDisponible)}
              unit="USD"
              accentColor="emerald"
              footer={
                <span className="font-semibold text-[#166534]">
                  {formatearPorcentaje(
                    balance.presupuestoDisponible,
                    balance.presupuestoTotalAsignado,
                  )}{" "}
                  saldo libre para nuevas becas
                </span>
              }
            />
          </section>

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="mb-4 flex flex-col justify-between gap-2 sm:flex-row sm:items-center">
              <div>
                <h2 className="font-display text-base font-bold text-[#0F172A]">
                  Disponibilidad de Cupos — {balance.cupoTotal} cupos totales
                </h2>
                <p className="text-xs text-[#64748B]">
                  Distribución operativa del cupo estudiantil del programa seleccionado.
                </p>
              </div>
              <span className="inline-flex items-center rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-semibold text-[#334155]">
                Ratio Fondo/Cupo: {formatearMonedaUsd(ratioFondoCupo)}
              </span>
            </div>

            <div className="flex h-4 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
              <div
                className="h-full bg-[#F97316] transition-all"
                style={{ width: formatearPorcentaje(balance.cuposOcupados, balance.cupoTotal) }}
                title={`Ocupados: ${balance.cuposOcupados}`}
              />
              <div
                className="h-full bg-[#F59E0B] transition-all"
                style={{ width: formatearPorcentaje(balance.cuposReservados, balance.cupoTotal) }}
                title={`Reservados: ${balance.cuposReservados}`}
              />
              <div
                className="h-full bg-[#10B981] transition-all"
                style={{ width: formatearPorcentaje(balance.cuposDisponibles, balance.cupoTotal) }}
                title={`Disponibles: ${balance.cuposDisponibles}`}
              />
            </div>

            <div className="mt-4 grid grid-cols-2 gap-3 text-xs sm:grid-cols-4">
              <div className="flex items-center gap-2 text-[#475569]">
                <span className="h-3 w-3 rounded-full bg-[#0F172A]" />
                Cupo Total: <strong className="text-[#0F172A]">{balance.cupoTotal}</strong>
              </div>
              <div className="flex items-center gap-2 text-[#475569]">
                <span className="h-3 w-3 rounded-full bg-[#F97316]" />
                Ocupados:{" "}
                <strong className="text-[#0F172A]">
                  {balance.cuposOcupados} (
                  {formatearPorcentaje(balance.cuposOcupados, balance.cupoTotal)})
                </strong>
              </div>
              <div className="flex items-center gap-2 text-[#475569]">
                <span className="h-3 w-3 rounded-full bg-[#F59E0B]" />
                Reservados:{" "}
                <strong className="text-[#0F172A]">
                  {balance.cuposReservados} (
                  {formatearPorcentaje(balance.cuposReservados, balance.cupoTotal)})
                </strong>
              </div>
              <div className="flex items-center gap-2 text-[#475569]">
                <span className="h-3 w-3 rounded-full bg-[#10B981]" />
                Disponibles:{" "}
                <strong className="text-[#0F172A]">
                  {balance.cuposDisponibles} (
                  {formatearPorcentaje(balance.cuposDisponibles, balance.cupoTotal)})
                </strong>
              </div>
            </div>
          </section>

          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="space-y-4 border-b border-[#E2E8F0] p-6">
              <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-center">
                <div>
                  <h2 className="font-display text-base font-bold text-[#0F172A]">
                    Bitácora Inmutable de Movimientos Presupuestarios
                  </h2>
                  <p className="text-xs text-[#64748B]">
                    Trazabilidad contable e inmutable de movimientos presupuestarios.
                  </p>
                </div>
                <span className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-medium text-[#475569]">
                  <Shield className="h-3.5 w-3.5 text-[#F97316]" />
                  Registro inmutable · Solo lectura
                </span>
              </div>

              <div className="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  onClick={() => {
                    setPagina(1);
                    setTipoFiltro("");
                  }}
                  className={`rounded-lg border px-2.5 py-1 text-[11px] font-semibold transition-colors ${
                    tipoFiltro === ""
                      ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                      : "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569] hover:bg-[#F1F5F9]"
                  }`}
                >
                  Todos
                </button>
                {TIPOS_MOVIMIENTO_PRESUPUESTARIO.map((tipo) => (
                  <button
                    key={tipo}
                    type="button"
                    onClick={() => {
                      setPagina(1);
                      setTipoFiltro(tipo);
                    }}
                    className={`rounded-lg border px-2.5 py-1 text-[11px] font-semibold transition-colors ${
                      tipoFiltro === tipo
                        ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                        : "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569] hover:bg-[#F1F5F9]"
                    }`}
                  >
                    {etiquetaTipoMovimiento(tipo)}
                  </button>
                ))}
              </div>

              <div className="flex flex-wrap items-start gap-2.5">
                <input
                  id="presupuesto-filtro-periodo"
                  name="presupuesto-filtro-periodo"
                  type="text"
                  aria-label="Filtrar movimientos por período académico"
                  value={periodoFiltro}
                  onChange={(e) => {
                    setPagina(1);
                    setPeriodoFiltro(e.target.value);
                  }}
                  placeholder="Período (ej. 2026-2)"
                  className="h-9 w-44 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs focus:border-[#F97316] focus:bg-white focus:outline-none"
                />
                <div className="flex flex-col gap-1">
                  <div className="relative w-full sm:w-72">
                    <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                    <input
                      id="presupuesto-filtro-referencia"
                      name="presupuesto-filtro-referencia"
                      type="text"
                      aria-label="Filtrar movimientos por identificador de referencia externa"
                      value={referenciaInput}
                      onChange={(e) => {
                        setPagina(1);
                        setReferenciaInput(e.target.value);
                      }}
                      placeholder="Filtrar por GUID de referencia externa..."
                      className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] pl-9 pr-3 font-mono text-xs focus:border-[#F97316] focus:bg-white focus:outline-none"
                    />
                  </div>
                  {errorGuid && <span className="text-[11px] text-[#DC2626]">{errorGuid}</span>}
                </div>
              </div>
            </div>

            <ProblemAlert error={errorMov} className="m-4" />

            {cargandoMov ? (
              <div className="space-y-2 p-6">
                <Skeleton className="h-9 w-full" />
                <Skeleton className="h-9 w-full" />
              </div>
            ) : movimientos.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<Wallet className="h-5 w-5" />}
                  title="Sin movimientos registrados"
                  description="No se encontraron movimientos para los filtros seleccionados."
                />
              </div>
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-xs">
                    <thead>
                      <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                        <th className="px-4 py-3 whitespace-nowrap">Fecha y Hora</th>
                        <th className="px-4 py-3 whitespace-nowrap">Tipo Movimiento</th>
                        <th className="px-4 py-3 whitespace-nowrap">Período</th>
                        <th className="px-4 py-3 whitespace-nowrap">Referencia Externa</th>
                        <th className="px-4 py-3">Descripción</th>
                        <th className="px-4 py-3 text-right whitespace-nowrap">Monto (USD)</th>
                        <th className="px-4 py-3 text-right whitespace-nowrap">Autor (GUID)</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#F1F5F9]">
                      {movimientos.map((m) => (
                        <tr key={m.id} className="hover:bg-[#F8FAFC]">
                          <td className="px-4 py-3 text-[#475569] whitespace-nowrap">
                            {formatearFechaHora(m.fechaMovimiento)}
                          </td>
                          <td className="px-4 py-3 whitespace-nowrap">
                            <Badge variant={badgeTipoMovimiento(m.tipoMovimiento)}>
                              {etiquetaTipoMovimiento(m.tipoMovimiento)}
                            </Badge>
                          </td>
                          <td className="px-4 py-3 font-medium text-[#475569]">
                            {m.periodoAcademicoId}
                          </td>
                          <td className="px-4 py-3 whitespace-nowrap">
                            {m.referenciaExternaId ? (
                              <button
                                type="button"
                                onClick={() =>
                                  void copiarTexto(m.referenciaExternaId ?? "", `ref-${m.id}`)
                                }
                                className="inline-flex items-center gap-1 font-mono text-[#2563EB] hover:underline"
                                title={m.referenciaExternaId}
                              >
                                <span>
                                  {copiadoId === `ref-${m.id}`
                                    ? "Copiado"
                                    : truncarGuid(m.referenciaExternaId)}
                                </span>
                                <Copy className="h-3 w-3 text-[#94A3B8]" />
                              </button>
                            ) : (
                              <span className="text-[#94A3B8]">—</span>
                            )}
                          </td>
                          <td className="max-w-xs truncate px-4 py-3 text-[#0F172A]">
                            {m.descripcion}
                          </td>
                          <td className="px-4 py-3 text-right font-mono font-bold text-[#0F172A] tabular-nums whitespace-nowrap">
                            {formatearMonedaUsd(m.monto)}
                          </td>
                          <td className="px-4 py-3 text-right whitespace-nowrap">
                            <button
                              type="button"
                              onClick={() => void copiarTexto(m.usuarioAutorId, `aut-${m.id}`)}
                              className="inline-flex items-center gap-1 rounded bg-[#F1F5F9] px-2 py-0.5 font-mono text-[#475569] hover:text-[#0F172A]"
                              title={m.usuarioAutorId}
                            >
                              {copiadoId === `aut-${m.id}`
                                ? "Copiado"
                                : truncarGuid(m.usuarioAutorId)}
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>

                <Pagination
                  pagina={pagina}
                  tamanoPagina={TAMANO_PAGINA}
                  totalRegistros={totalRegistros}
                  onChangePagina={setPagina}
                  etiquetaEntidad="movimientos"
                />
              </>
            )}
          </section>

          <CierrePeriodoModal
            open={modalCierreAbierto}
            onClose={() => setModalCierreAbierto(false)}
            balance={balance}
            periodoInicial={programaActual?.periodoInicialId ?? "2026-2"}
            onSuccess={(resp) => {
              setBalance(resp.balanceResultante);
              setMensajeExito(
                `Período ${resp.periodoAcademicoId} cerrado. Saldo no ejecutado consolidado: ${formatearMonedaUsd(resp.saldoNoEjecutadoConsolidado)}. Estado: ${resp.estadoProgramaResultante}.`,
              );
              void cargarProgramas();
              void cargarMovimientos(balance.programaBecaId);
            }}
          />
        </>
      )}
    </div>
  );
}
