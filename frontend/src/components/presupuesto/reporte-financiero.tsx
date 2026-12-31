"use client";

import { useEffect, useRef, useState } from "react";
import { Download, FileSpreadsheet, RefreshCw } from "lucide-react";
import { descargarBlob, formatearMonto } from "@/components/auditoria/auditoria-utils";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { exportarReporteFinanciero, obtenerReporteFinanciero } from "@/lib/api/ms-aud/reporte-financiero.service";
import type { ReporteFinancieroPrograma } from "@/lib/api/ms-aud/types";
import { formatearFechaHora } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import { textoVisible } from "@/lib/presentacion";

export function ReporteFinanciero({ programaId }: { programaId: string }) {
  const [reporte, setReporte] = useState<ReporteFinancieroPrograma | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [cargando, setCargando] = useState(true);
  const [exportando, setExportando] = useState(false);
  const [revision, setRevision] = useState(0);
  const descarga = useRef<AbortController | null>(null);

  useEffect(() => {
    const control = new AbortController();
    setCargando(true);
    setReporte(null);
    setError(null);
    obtenerReporteFinanciero(programaId, control.signal)
      .then((datos) => {
        if (control.signal.aborted) return;
        if (datos.corte.programaBecaId.toLowerCase() !== programaId.toLowerCase()) {
          throw new Error("El reporte recibido no corresponde al programa seleccionado.");
        }
        setReporte(datos);
      })
      .catch((e: unknown) => {
        if (control.signal.aborted || (e instanceof ApiProblemError && e.status === 404)) return;
        setError(e);
      })
      .finally(() => {
        if (!control.signal.aborted) setCargando(false);
      });
    return () => {
      control.abort();
      descarga.current?.abort();
    };
  }, [programaId, revision]);

  async function exportar() {
    if (!reporte || descarga.current) return;
    const control = new AbortController();
    descarga.current = control;
    setExportando(true);
    setError(null);
    try {
      const archivo = await exportarReporteFinanciero(programaId, control.signal);
      if (!control.signal.aborted) descargarBlob(archivo, "estado-financiero.xlsx");
    } catch (e) {
      if (!control.signal.aborted) setError(e);
    } finally {
      descarga.current = null;
      if (!control.signal.aborted) setExportando(false);
    }
  }

  return (
    <section aria-label="Reporte financiero" aria-busy={cargando} className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-display text-xl font-bold text-[#0F172A]">Estado financiero del programa</h2>
        <div className="flex flex-wrap gap-2">
          <button type="button" disabled={cargando || exportando}
            onClick={() => setRevision((valor) => valor + 1)}
            className="inline-flex h-10 items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-50">
            <RefreshCw className="h-4 w-4" /> Actualizar
          </button>
          <button type="button" disabled={!reporte || cargando || exportando} onClick={exportar}
            className="inline-flex h-10 items-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-[#0F172A] hover:bg-[#FF8419] disabled:opacity-50">
            <Download className="h-4 w-4" /> {exportando ? "Descargando…" : "Exportar Excel"}
          </button>
        </div>
      </div>
      <ProblemAlert error={humanizarErrorServidor(error, new Map())} ocultarMetadatosTecnicos />
      {cargando ? (
        <Skeleton className="h-36 w-full" />
      ) : reporte ? (
        <Corte reporte={reporte} />
      ) : !error ? (
        <EmptyState icon={<FileSpreadsheet className="h-5 w-5" />} title="Sin corte financiero"
          description="Este programa aún no tiene un reporte disponible. Vuelve a actualizar cuando se registren movimientos." />
      ) : null}
    </section>
  );
}

function Corte({ reporte }: { reporte: ReporteFinancieroPrograma }) {
  const { corte, liberadoRevocadas } = reporte;
  const periodos = usePeriodosPrograma([corte.periodoAcademicoId]);
  const moneda = textoVisible(corte.moneda);
  const monto = (valor: number) => formatearMonto(valor, moneda);
  const compromisos = [
    ["Ofertas pendientes", corte.ofertasPendientes, corte.comprometidoOfertasPendientes],
    ["Renovaciones en curso", corte.reservasRenovacion, corte.reservasRenovacionEnCurso],
    ["Becas activas", corte.becasActivas, corte.comprometidoBecasActivas],
    ["Becas suspendidas", corte.becasSuspendidas, corte.comprometidoBecasSuspendidas],
  ] as const;
  const cupos = [
    ["Ocupados por becas activas", corte.cuposOcupadosActivos],
    ["Suspendidos", corte.cuposSuspendidos],
    ["Retenidos en ofertas", corte.cuposRetenidosEnOfertas],
    ["Disponibles", corte.cuposDisponibles],
  ] as const;

  return (
    <>
      <div className="flex flex-wrap items-center gap-3 text-sm text-[#475569]">
        <Badge variant="info">Solo lectura</Badge>
        <span>Período {nombrePeriodo(periodos, corte.periodoAcademicoId)}</span>
        <span>Último corte · {textoVisible(formatearFechaHora(corte.fechaCorte))}</span>
        <span>Moneda · {moneda}</span>
      </div>
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <KpiCard label="Presupuesto asignado" value={monto(corte.presupuestoTotalAsignado)} />
        <KpiCard label="Comprometido" value={monto(corte.comprometido)} accentColor="amber" />
        <KpiCard label="Desembolsado" value={monto(corte.montoDesembolsadoEjecutado)} accentColor="blue" />
        <KpiCard label="Disponible" value={monto(corte.presupuestoDisponible)} accentColor="emerald" />
      </div>
      <div className="grid items-start gap-4 lg:grid-cols-[3fr_2fr]">
        <div className="min-w-0 overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          <h3 className="p-5 font-display font-bold">Desglose del compromiso</h3>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm tabular-nums">
              <thead className="bg-[#F8FAFC] text-xs text-[#475569]">
                <tr><th className="px-5 py-3">Concepto</th><th className="text-right">Cantidad</th><th className="px-5 text-right">Monto</th></tr>
              </thead>
              <tbody>
                {compromisos.map(([nombre, cantidad, importe]) => (
                  <tr key={nombre} className="border-t border-[#F1F5F9]">
                    <th scope="row" className="px-5 py-3 font-medium">{nombre}</th>
                    <td className="text-right">{cantidad}</td>
                    <td className="whitespace-nowrap px-5 text-right font-semibold">{monto(importe)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="border-t border-[#E2E8F0] p-5 text-sm text-[#475569]">
            Las ofertas y renovaciones reservan <strong>{monto(corte.presupuestoReservado)}</strong> del total comprometido.
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
          <h3 className="flex justify-between font-display font-bold">Cupos del programa <span>{corte.cupoTotal}</span></h3>
          <dl className="mt-3 divide-y divide-[#F1F5F9] text-sm">
            {cupos.map(([nombre, cantidad]) => (
              <div key={nombre} className="flex justify-between gap-2 py-3">
                <dt>{nombre}</dt><dd className="font-semibold tabular-nums">{cantidad}</dd>
              </div>
            ))}
          </dl>
          <p className="mt-2 rounded-lg bg-[#F8FAFC] p-3 text-sm text-[#475569]">
            Liberado por revocaciones definitivas del período: <strong>{monto(liberadoRevocadas)}</strong>.
            Este importe ya se refleja en el saldo disponible.
          </p>
        </div>
      </div>
    </>
  );
}
