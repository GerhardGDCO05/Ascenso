"use client";

import { useEffect, useState } from "react";
import { CampoPeriodoPrograma, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { AlertTriangle, CheckCircle2, Info } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { textoVisible } from "@/lib/presentacion";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { formatearMonedaUsd } from "@/lib/api/ms-prg/formatters";
import { cerrarPeriodoPrograma } from "@/lib/api/ms-prg/presupuesto.service";
import type {
  BalancePresupuestarioProgramaResponse,
  CierrePeriodoProgramaResponse,
} from "@/lib/api/ms-prg/types";

export interface CierrePeriodoModalProps {
  open: boolean;
  onClose: () => void;
  balance: BalancePresupuestarioProgramaResponse;
  periodoInicial: string;
  onSuccess: (respuesta: CierrePeriodoProgramaResponse) => void;
}

export function CierrePeriodoModal({
  open,
  onClose,
  balance,
  periodoInicial,
  onSuccess,
}: CierrePeriodoModalProps) {
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState(periodoInicial);
  const periodos = usePeriodosPrograma([open ? periodoAcademicoId : null]);
  const [observaciones, setObservaciones] = useState("");
  const [cerrarDefinitivamente, setCerrarDefinitivamente] = useState(false);
  const [ejecutando, setEjecutando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const tieneReservasPendientes =
    balance.presupuestoReservado > 0 || balance.cuposReservados > 0;

  useEffect(() => {
    if (!open) return;
    setError(null);
    setPeriodoAcademicoId(periodoInicial || "2026-2");
    setObservaciones("");
    setCerrarDefinitivamente(false);
  }, [open, periodoInicial, balance.programaBecaId]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);

    if (!periodoAcademicoId.trim() || !observaciones.trim()) {
      setError(new Error("Debes indicar el período académico y las observaciones contables."));
      return;
    }

    setEjecutando(true);
    try {
      const resp = await cerrarPeriodoPrograma(balance.programaBecaId, {
        periodoAcademicoId: periodoAcademicoId.trim(),
        observaciones: observaciones.trim(),
        cerrarProgramaDefinitivamente: cerrarDefinitivamente,
      });
      onSuccess(resp);
      onClose();
    } catch (err) {
      // No cerrar el modal para que el usuario vea el detalle 400/403/409/422.
      setError(err);
    } finally {
      setEjecutando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="Conciliación contable"
      title="Ejecutar Cierre Contable de Período"
      subtitle={[textoVisible(balance.codigo), textoVisible(balance.nombre)].filter(Boolean).join(" · ") || "Programa seleccionado"}
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={ejecutando}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-cierre-periodo"
            disabled={ejecutando}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#EA580C] px-5 text-sm font-semibold text-white hover:bg-[#C2410C] disabled:opacity-70"
          >
            <CheckCircle2 className="h-4 w-4" />
            <span>{ejecutando ? "Procesando cierre..." : "Confirmar cierre contable"}</span>
          </button>
        </>
      }
    >
      <form id="form-cierre-periodo" onSubmit={manejarSubmit} className="space-y-4">
        <ProblemAlert error={error} ocultarMetadatosTecnicos onDismiss={() => setError(null)} />

        {tieneReservasPendientes ? (
          <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
            <p className="leading-relaxed">
              <strong>Pre-validación:</strong> Se detectan{" "}
              <strong>{balance.cuposReservados} cupos reservados</strong> (
              {formatearMonedaUsd(balance.presupuestoReservado)}). El cierre contable no podrá
              completarse mientras existan reservas activas pendientes en el período.
            </p>
          </div>
        ) : (
          <div className="flex items-start gap-2.5 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-3.5 text-xs text-[#92400E]">
            <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
            <p className="leading-relaxed">
              <strong>Pre-validación contable:</strong> No se registran reservas pendientes. El
              saldo no ejecutado quedará consolidado en la bitácora inmutable de movimientos.
            </p>
          </div>
        )}

        <div className="grid grid-cols-2 gap-3">
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
            <span className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
              Presupuesto Ejecutado
            </span>
            <p className="mt-1 font-display text-base font-bold text-[#0F172A] tabular-nums">
              {formatearMonedaUsd(balance.presupuestoEjecutado)}
            </p>
          </div>
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
            <span className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
              Saldo No Ejecutado
            </span>
            <p className="mt-1 font-display text-base font-bold text-[#166534] tabular-nums">
              {formatearMonedaUsd(balance.presupuestoDisponible)}
            </p>
          </div>
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Período Académico a Cerrar *
          </label>
          <CampoPeriodoPrograma
            periodos={periodos}
            valor={periodoAcademicoId}
            onChange={setPeriodoAcademicoId}
            className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-sm focus:border-[#F97316] focus:bg-white focus:outline-none"
          />
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Observaciones Contables y Acta de Cierre *
          </label>
          <textarea
            rows={3}
            required
            value={observaciones}
            onChange={(e) => setObservaciones(e.target.value)}
            placeholder="Cierre ordinario tras conciliación con universidades aliadas..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm focus:border-[#F97316] focus:bg-white focus:outline-none"
          />
        </div>

        <label className="flex cursor-pointer items-start gap-2.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs text-[#334155]">
          <input
            type="checkbox"
            checked={cerrarDefinitivamente}
            onChange={(e) => setCerrarDefinitivamente(e.target.checked)}
            className="mt-0.5 h-4 w-4 accent-[#EA580C]"
          />
          <span>
            <strong className="text-[#0F172A]">Cerrar programa definitivamente</strong> (el programa pasará de forma irreversible a estado <code>CERRADO</code>).
          </span>
        </label>
      </form>
    </Modal>
  );
}
