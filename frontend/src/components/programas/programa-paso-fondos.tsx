"use client";

import { useState } from "react";
import { CampoPeriodoPrograma, nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { referenciaVisible } from "@/lib/presentacion";
import { ArrowRight, CheckCircle2, Plus, Wallet } from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { formatearMonedaUsd } from "@/lib/api/ms-prg/formatters";
import {
  asignarPresupuestoDonantes,
  reajustarPresupuestoDonante,
} from "@/lib/api/ms-prg/programas.service";
import type { DonanteResumenDto, ProgramaBecaDetalleDto } from "@/lib/api/ms-prg/types";

export interface ProgramaPasoFondosProps {
  programa: ProgramaBecaDetalleDto;
  donantes: DonanteResumenDto[];
  onActualizado: (actualizado: ProgramaBecaDetalleDto, mensaje: string) => void;
  onContinuarPaso3: () => void;
}

export function ProgramaPasoFondos({
  programa,
  donantes,
  onActualizado,
  onContinuarPaso3,
}: ProgramaPasoFondosProps) {
  const donantesActivos = donantes.filter((d) => d.estadoDonante === "ACTIVO");
  const mapaDonantes = new Map(donantes.map((d) => [d.id, d.razonSocialNombre]));

  const esMontoFijo = programa.politicaCobertura.modalidad === "MONTO_FIJO";
  const objetivoPresupuesto = esMontoFijo
    ? Number((programa.cupoTotal * programa.politicaCobertura.montoFijoPeriodo).toFixed(2))
    : null;
  const diferenciaObjetivo =
    objetivoPresupuesto !== null
      ? Number((objetivoPresupuesto - programa.presupuestoTotalAsignado).toFixed(2))
      : null;
  const presupuestoCubierto =
    objetivoPresupuesto !== null
      ? Math.abs(programa.presupuestoTotalAsignado - objetivoPresupuesto) < 0.01
      : programa.presupuestoTotalAsignado > 0;
  const excedeObjetivo = diferenciaObjetivo !== null && diferenciaObjetivo < -0.009;
  const restantePorAsignar =
    diferenciaObjetivo !== null ? Math.max(0, diferenciaObjetivo) : null;

  const [donanteId, setDonanteId] = useState(donantesActivos[0]?.id ?? "");
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState(programa.periodoInicialId);
  const periodos = usePeriodosPrograma([
    periodoAcademicoId,
    ...programa.asignacionesFondo.map((a) => a.periodoAcademicoId),
  ]);
  const [montoAsignado, setMontoAsignado] = useState("");
  const [asignando, setAsignando] = useState(false);
  const [errorAsignar, setErrorAsignar] = useState<unknown>(null);

  const [asignacionReajusteId, setAsignacionReajusteId] = useState<string | null>(null);
  const [montoAReducir, setMontoAReducir] = useState("");
  const [reajustando, setReajustando] = useState(false);
  const [errorReajuste, setErrorReajuste] = useState<unknown>(null);

  async function manejarAsignar(event: React.FormEvent) {
    event.preventDefault();
    setErrorAsignar(null);
    const monto = Number.parseFloat(montoAsignado.replace(/,/g, ""));
    if (!donanteId || !Number.isFinite(monto) || monto <= 0) {
      setErrorAsignar(new Error("Selecciona un donante activo y un monto mayor a 0."));
      return;
    }

    if (esMontoFijo && restantePorAsignar !== null && monto > restantePorAsignar + 0.001) {
      setErrorAsignar(
        new Error(
          `El monto supera lo que falta para cubrir el programa. Máximo permitido: ${formatearMonedaUsd(restantePorAsignar)} USD.`,
        ),
      );
      return;
    }

    setAsignando(true);
    try {
      const actualizado = await asignarPresupuestoDonantes(programa.id, {
        asignaciones: [
          {
            donanteId,
            periodoAcademicoId: periodoAcademicoId.trim(),
            montoAsignado: monto,
          },
        ],
      });
      setMontoAsignado("");
      onActualizado(actualizado, "Fondos asignados al programa correctamente.");
    } catch (err) {
      setErrorAsignar(err);
    } finally {
      setAsignando(false);
    }
  }

  async function manejarReajustar(event: React.FormEvent) {
    event.preventDefault();
    if (!asignacionReajusteId) return;
    setErrorReajuste(null);

    const monto = Number.parseFloat(montoAReducir.replace(/,/g, ""));
    if (!Number.isFinite(monto) || monto <= 0) {
      setErrorReajuste(new Error("El monto a reducir debe ser mayor a 0."));
      return;
    }

    setReajustando(true);
    try {
      const actualizado = await reajustarPresupuestoDonante(programa.id, asignacionReajusteId, {
        montoAReducir: monto,
      });
      setAsignacionReajusteId(null);
      setMontoAReducir("");
      onActualizado(actualizado, "Asignación presupuestaria reajustada.");
    } catch (err) {
      setErrorReajuste(err);
    } finally {
      setReajustando(false);
    }
  }

  return (
    <div className="space-y-5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5">
      <div
        className={`flex flex-wrap items-center justify-between gap-3 rounded-xl border p-4 ${
          presupuestoCubierto && esMontoFijo
            ? "border-[#BBF7D0] bg-[#DCFCE7]/70"
            : excedeObjetivo
              ? "border-[#FECACA] bg-[#FEF2F2]"
              : "border-[#FDE68A] bg-[#FEF3C7]/70"
        }`}
      >
        <div
          className={`flex flex-col gap-1 ${
            presupuestoCubierto && esMontoFijo
              ? "text-[#166534]"
              : excedeObjetivo
                ? "text-[#991B1B]"
                : "text-[#92400E]"
          }`}
        >
          <div className="flex items-center gap-2.5">
            {presupuestoCubierto && esMontoFijo ? (
              <CheckCircle2 className="h-5 w-5 shrink-0" />
            ) : (
              <Wallet className="h-5 w-5 shrink-0" />
            )}
            <span className="text-sm font-semibold">
              Presupuesto Total Asignado:{" "}
              <strong className="font-display text-base tabular-nums">
                {formatearMonedaUsd(programa.presupuestoTotalAsignado)} USD
              </strong>
              {objetivoPresupuesto !== null && (
                <>
                  {" "}
                  /{" "}
                  <strong className="font-display text-base tabular-nums">
                    {formatearMonedaUsd(objetivoPresupuesto)} USD
                  </strong>{" "}
                  necesarios
                </>
              )}
            </span>
          </div>
          {objetivoPresupuesto !== null && (
            <span className="pl-7 text-xs opacity-90">
              {programa.cupoTotal} cupo(s) ×{" "}
              {formatearMonedaUsd(programa.politicaCobertura.montoFijoPeriodo)} por becario
              {restantePorAsignar !== null && restantePorAsignar > 0
                ? ` · Faltan ${formatearMonedaUsd(restantePorAsignar)} USD por asignar`
                : excedeObjetivo && diferenciaObjetivo !== null
                  ? ` · Excede el total por ${formatearMonedaUsd(Math.abs(diferenciaObjetivo))} USD (reajusta una asignación)`
                  : " · Presupuesto completo (100%)"}
            </span>
          )}
        </div>
        <span className="text-xs font-medium text-[#475569]">
          {programa.asignacionesFondo.length} asignación(es) registradas
        </span>
      </div>

      <PermissionGate
        permission="programas:asignar_cupos"
        fallback={
          <div className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] p-3 text-xs text-[#92400E]">
            Tu perfil no cuenta con permiso para asignar o modificar fondos y cupos.
          </div>
        }
      >
        <form
          onSubmit={manejarAsignar}
          className="space-y-3 rounded-xl border border-[#E2E8F0] bg-white p-4"
        >
          <ProblemAlert error={errorAsignar} onDismiss={() => setErrorAsignar(null)} />
          <div className="grid grid-cols-1 gap-3 lg:grid-cols-12 lg:items-end">
            <div className="lg:col-span-5">
              <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
                Donante Disponible *
              </label>
              <select
                value={donanteId}
                onChange={(e) => setDonanteId(e.target.value)}
                required
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs focus:border-[#F97316] focus:outline-none"
              >
                <option value="">Selecciona un donante...</option>
                {donantesActivos.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.razonSocialNombre} — Disponible:{" "}
                    {formatearMonedaUsd(d.saldoDisponibleAsignacion)}
                  </option>
                ))}
              </select>
            </div>
            <div className="lg:col-span-2">
              <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Período *</label>
              <CampoPeriodoPrograma
                periodos={periodos}
                valor={periodoAcademicoId}
                onChange={setPeriodoAcademicoId}
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs focus:border-[#F97316] focus:outline-none"
              />
            </div>
            <div className="lg:col-span-3">
              <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
                Monto a Asignar (USD) *
              </label>
              <input
                type="number"
                min="0.01"
                step="0.01"
                required
                value={montoAsignado}
                onChange={(e) => setMontoAsignado(e.target.value)}
                placeholder="25000.00"
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs tabular-nums focus:border-[#F97316] focus:outline-none"
              />
            </div>
            <div className="lg:col-span-2">
              <button
                type="submit"
                disabled={asignando || (esMontoFijo && restantePorAsignar === 0)}
                className="inline-flex h-10 w-full items-center justify-center gap-1 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:bg-[#CBD5E1] disabled:text-[#64748B]"
              >
                <Plus className="h-4 w-4" />
                {asignando ? "..." : "Asignar"}
              </button>
            </div>
          </div>
        </form>
      </PermissionGate>

      <div className="overflow-x-auto rounded-xl border border-[#E2E8F0] bg-white">
        <table className="w-full text-left text-xs">
          <thead>
            <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase text-[#64748B]">
              <th className="px-4 py-3">Donante</th>
              <th className="px-4 py-3">Período</th>
              <th className="px-4 py-3 text-right">Monto Asignado</th>
              <th className="px-4 py-3 text-center">Estado</th>
              <th className="px-4 py-3 text-right">Acción</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#F1F5F9]">
            {programa.asignacionesFondo.length === 0 ? (
              <tr>
                <td colSpan={5} className="px-4 py-6 text-center text-[#64748B]">
                  Aún no hay asignaciones presupuestarias registradas para este programa.
                </td>
              </tr>
            ) : (
              programa.asignacionesFondo.map((a) => (
                <tr key={a.id} className="hover:bg-[#F8FAFC]">
                  <td className="px-4 py-3 font-medium text-[#0F172A]">
                    {mapaDonantes.get(a.donanteId) ?? (
                      <span className="font-mono text-[#64748B]">{referenciaVisible(a.donanteId, "Donante")}</span>
                    )}
                  </td>
                  <td className="px-4 py-3 text-[#475569]">{nombrePeriodo(periodos, a.periodoAcademicoId)}</td>
                  <td className="px-4 py-3 text-right font-semibold text-[#0F172A] tabular-nums">
                    {formatearMonedaUsd(a.montoAsignado)}
                  </td>
                  <td className="px-4 py-3 text-center">
                    <Badge variant={a.estado === "ASIGNADA" ? "info" : "neutral"}>{a.estado}</Badge>
                  </td>
                  <td className="px-4 py-3 text-right">
                    <PermissionGate permission="programas:asignar_cupos">
                      <button
                        type="button"
                        disabled={a.estado !== "ASIGNADA"}
                        onClick={() => {
                          setErrorReajuste(null);
                          setMontoAReducir("");
                          setAsignacionReajusteId(a.id);
                        }}
                        className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1 text-xs font-medium text-[#0F172A] hover:bg-[#F1F5F9] disabled:opacity-45"
                      >
                        Reajustar monto
                      </button>
                    </PermissionGate>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-white px-4 py-3">
        <p className="text-xs text-[#64748B]">
          {presupuestoCubierto
            ? "Presupuesto listo. Puedes continuar a configurar elegibilidad y permanencia."
            : esMontoFijo && objetivoPresupuesto !== null
              ? excedeObjetivo
                ? `Reduce el exceso asignado para igualar exactamente ${formatearMonedaUsd(objetivoPresupuesto)} USD antes de continuar.`
                : `Asigna ${formatearMonedaUsd(restantePorAsignar ?? 0)} USD restantes para completar ${formatearMonedaUsd(objetivoPresupuesto)} USD y habilitar el Paso 3.`
              : "Asigna al menos un fondo mayor a $0.00 USD para habilitar el Paso 3."}
        </p>
        <button
          type="button"
          disabled={!presupuestoCubierto}
          onClick={onContinuarPaso3}
          className="inline-flex h-10 shrink-0 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:bg-[#E2E8F0] disabled:text-[#94A3B8]"
        >
          <span>Continuar al Paso 3</span>
          <ArrowRight className="h-4 w-4" />
        </button>
      </div>

      <Modal
        open={Boolean(asignacionReajusteId)}
        onClose={() => setAsignacionReajusteId(null)}
        title="Reajustar Asignación de Donante"
        subtitle="Devuelve parte del monto asignado al saldo disponible del donante."
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setAsignacionReajusteId(null)}
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-medium text-[#0F172A]"
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-reajuste-fondo"
              disabled={reajustando}
              className="h-9 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
            >
              {reajustando ? "Reajustando..." : "Confirmar reajuste"}
            </button>
          </>
        }
      >
        <form id="form-reajuste-fondo" onSubmit={manejarReajustar} className="space-y-3">
          <ProblemAlert error={errorReajuste} onDismiss={() => setErrorReajuste(null)} />
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Monto a Reducir (USD) *
            </label>
            <input
              type="number"
              min="0.01"
              step="0.01"
              required
              value={montoAReducir}
              onChange={(e) => setMontoAReducir(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </form>
      </Modal>
    </div>
  );
}
