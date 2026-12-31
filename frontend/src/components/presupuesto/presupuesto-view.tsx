"use client";

import { CampoReferencia } from "@/components/ui/campo-referencia";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useSession } from "next-auth/react";
import {
  CheckCircle2,
  Copy,
  FileSpreadsheet,
  Download,
  Lock,
  RefreshCw,
  Shield,
  Wallet,
} from "lucide-react";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { ReporteFinanciero } from "./reporte-financiero";
import { CierrePeriodoModal } from "@/components/presupuesto/cierre-periodo-modal";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { puedeCerrarPeriodoPresupuesto, puedeVerReporteFinanciero } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import {
  esGuidValido,
  formatearFechaHora,
  formatearMonedaUsd,
  formatearPorcentaje,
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
  const [mostrarReporte, setMostrarReporte] = useState(false);
  const puedeConsultar = puedeVerReporteFinanciero(session?.user?.roles, session?.user?.permissions);
  const enReporte = puedeConsultar && mostrarReporte;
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
  const [referenciaFiltro, setReferenciaFiltro] = useState("");
  const [cargandoMov, setCargandoMov] = useState(false);
  const [errorMov, setErrorMov] = useState<unknown>(null);

  const [modalCierreAbierto, setModalCierreAbierto] = useState(false);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarProgramas = useCallback(async () => {
    setCargandoProgramas(true);
    setErrorProgramas(null);
    try {
      const opciones: ProgramaBecaResumenDto[] = [];
      for (let pagina = 1; ; pagina++) {
        const resp = await consultarProgramas({ pagina, tamanoPagina: 100 });
        opciones.push(...resp.items);
        if (!resp.items.length || !resp.totalRegistros || opciones.length >= resp.totalRegistros) break;
      }
      setProgramas(opciones);
      setProgramaId((prev) => {
        if (prev && opciones.some((p) => p.id === prev)) return prev;
        return opciones[0]?.id ?? "";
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
      setCargandoMov(true);
      setErrorMov(null);
      try {
        const resp = await consultarMovimientosPresupuestarios(id, {
          pagina,
          tamanoPagina: TAMANO_PAGINA,
          tipoMovimiento: tipoFiltro || undefined,
          periodoAcademicoId: periodoFiltro.trim() || undefined,
          referenciaExternaId: referenciaFiltro || undefined,
        });
        setMovimientos(resp.items);
        setTotalRegistros(resp.totalRegistros);
      } catch (err) {
        setErrorMov(err);
      } finally {
        setCargandoMov(false);
      }
    },
    [pagina, tipoFiltro, periodoFiltro, referenciaFiltro],
  );

  useEffect(() => {
    void cargarProgramas();
  }, [cargarProgramas]);

  useEffect(() => {
    if (enReporte || !programaId) {
      setBalance(null);
      setMovimientos([]);
      return;
    }
    void cargarBalance(programaId);
  }, [programaId, cargarBalance, enReporte]);

  useEffect(() => {
    if (enReporte || !programaId) return;
    void cargarMovimientos(programaId);
  }, [programaId, cargarMovimientos, enReporte]);

  const programaActual = programas.find((p) => p.id === programaId) ?? null;

  const periodos = usePeriodosPrograma([
    programaActual?.periodoInicialId,
    ...movimientos.map((m) => m.periodoAcademicoId),
  ]);

  function autorMovimiento(id: string) {
    return session?.user?.id === id
      ? textoVisible(session.user.name, "Mi usuario")
      : referenciaVisible(id, "Usuario");
  }

  function filtrarReferencia(id: string) {
    if (id && !esGuidValido(id)) return;
    setPagina(1);
    setReferenciaFiltro(id);
  }

  function exportarCsv() {
    if (!balance) return;
    descargarCsv(
      `movimientos-${textoVisible(balance.codigo, "programa")}-p${pagina}`,
      [
        "Movimiento",
        "Fecha",
        "Tipo Movimiento",
        "Período",
        "Referencia externa",
        "Descripción",
        "Monto (USD)",
        "Autor",
      ],
      movimientos.map((m) => [
        referenciaVisible(m.id, "Movimiento"),
        m.fechaMovimiento,
        etiquetaTipoMovimiento(m.tipoMovimiento),
        nombrePeriodo(periodos, m.periodoAcademicoId),
        m.referenciaExternaId ? referenciaVisible(m.referenciaExternaId, "Externa") : "",
        textoVisible(m.descripcion, etiquetaTipoMovimiento(m.tipoMovimiento)),
        m.monto.toFixed(2),
        autorMovimiento(m.usuarioAutorId),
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
                setReferenciaFiltro("");
                setProgramaId(e.target.value);
              }}
              aria-label="Seleccionar programa"
              className="h-9 min-w-0 max-w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm font-semibold text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              {programas.length === 0 ? (
                <option value="">Sin programas disponibles</option>
              ) : (
                programas.map((p) => (
                  <option key={p.id} value={p.id}>
                    {[textoVisible(p.codigo), textoVisible(p.nombre)].filter(Boolean).join(" · ") || referenciaVisible(p.id, "Programa")}
                  </option>
                ))
              )}
            </select>
            {!enReporte && balance && (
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
            {enReporte
              ? "Consulta el último corte registrado o descarga el reporte para compartirlo con un donante."
              : "Balance financiero en tiempo real, control de cupos y bitácora inmutable de movimientos presupuestarios."}
          </p>
        </div>

        <div hidden={enReporte} className="flex flex-wrap items-center gap-2.5 shrink-0">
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

      {puedeConsultar && (
        <div role="group" aria-label="Vistas del presupuesto" className="flex flex-wrap gap-1 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs">
          {[
            { reporte: false, titulo: "Balance y movimientos", Icono: Wallet },
            { reporte: true, titulo: "Reporte financiero", Icono: FileSpreadsheet },
          ].map(({ reporte, titulo, Icono }) => (
            <button key={titulo} type="button" aria-pressed={enReporte === reporte}
              onClick={() => setMostrarReporte(reporte)}
              className="inline-flex items-center gap-2 rounded-lg border border-transparent px-3 py-2 text-sm font-semibold text-[#475569] hover:bg-[#F8FAFC] aria-pressed:border-[#FED7AA] aria-pressed:bg-[#FFF7ED] aria-pressed:text-[#C2410C]">
              <Icono className="h-4 w-4" /> {titulo}
            </button>
          ))}
        </div>
      )}

      {!enReporte && mensajeExito && (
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

      <ProblemAlert error={errorProgramas} ocultarMetadatosTecnicos />
      {!enReporte && <ProblemAlert error={errorBalance} ocultarMetadatosTecnicos />}

      {enReporte ? (
        programaId ? (
          <ReporteFinanciero key={programaId} programaId={programaId} />
        ) : cargandoProgramas ? (
          <Skeleton className="h-32 w-full" />
        ) : (
          <EmptyState title="Sin programas disponibles" description="Se necesita un programa para consultar el reporte."
            action={<button type="button" className="font-semibold text-[#C2410C]" onClick={() => void cargarProgramas()}>Actualizar</button>} />
        )
      ) : cargandoBalance ? (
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
                {!referenciaFiltro ? (
                  <CampoReferencia entidad="Movimiento" valor="" onCambiar={filtrarReferencia} />
                ) : (
                  <button
                    type="button"
                    onClick={() => filtrarReferencia("")}
                    className="h-9 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3 text-xs font-semibold text-[#C2410C]"
                  >
                    Quitar filtro de referencia · {referenciaVisible(referenciaFiltro, "Externa")}
                  </button>
                )}
              </div>
            </div>

            <ProblemAlert error={errorMov} className="m-4" ocultarMetadatosTecnicos />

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
                        <th className="px-4 py-3 text-right whitespace-nowrap">Autor</th>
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
                            {nombrePeriodo(periodos, m.periodoAcademicoId)}
                          </td>
                          <td className="px-4 py-3 whitespace-nowrap">
                            {m.referenciaExternaId ? (
                              <span className="inline-flex items-center gap-2">
                                <button
                                  type="button"
                                  onClick={() => filtrarReferencia(m.referenciaExternaId ?? "")}
                                  className="text-[#2563EB] hover:underline"
                                  title="Filtrar movimientos con esta referencia"
                                >
                                  {referenciaVisible(m.referenciaExternaId, "Externa")}
                                </button>
                                <CopiarReferencia valor={m.referenciaExternaId} entidad="movimiento" />
                              </span>
                            ) : (
                              <span className="text-[#94A3B8]">—</span>
                            )}
                          </td>
                          <td className="max-w-xs truncate px-4 py-3 text-[#0F172A]">
                            {textoVisible(m.descripcion, etiquetaTipoMovimiento(m.tipoMovimiento))}
                          </td>
                          <td className="px-4 py-3 text-right font-mono font-bold text-[#0F172A] tabular-nums whitespace-nowrap">
                            {formatearMonedaUsd(m.monto)}
                          </td>
                          <td className="px-4 py-3 text-right whitespace-nowrap">
                            {autorMovimiento(m.usuarioAutorId)}{" "}
                            <CopiarReferencia valor={m.usuarioAutorId} entidad="autor" />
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
                `Período ${nombrePeriodo(periodos, resp.periodoAcademicoId)} cerrado. Saldo no ejecutado consolidado: ${formatearMonedaUsd(resp.saldoNoEjecutadoConsolidado)}. Estado: ${resp.estadoProgramaResultante}.`,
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

function CopiarReferencia({ valor, entidad }: { valor: string; entidad: string }) {
  const [resultado, setResultado] = useState("");
  return (
    <button type="button" aria-label={`Copiar referencia del ${entidad}`}
      className="inline-flex items-center gap-1 text-xs text-[#475569]"
      onClick={async () => {
        try {
          await navigator.clipboard.writeText(valor);
          setResultado("Copiada");
        } catch {
          setResultado("No se pudo copiar");
        }
      }}>
      <Copy className="h-3.5 w-3.5" aria-hidden="true" />
      <span aria-live="polite">{resultado}</span>
    </button>
  );
}
