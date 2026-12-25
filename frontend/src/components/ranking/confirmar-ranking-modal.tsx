"use client";

import { useEffect, useState, type FormEvent } from "react";
import { AlertTriangle, CheckCircle2, Lock } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import {
  formatearMonedaUsd,
  humanizarErrorRanking,
} from "@/components/ranking/ranking-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { confirmarRankingConvocatoria } from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type { RankingConvocatoriaDto } from "@/lib/api/ms-pos/types";

export interface ConfirmarRankingModalProps {
  open: boolean;
  convocatoriaId: string;
  ranking: RankingConvocatoriaDto | null;
  codigosPostulacion: ReadonlyMap<string, string>;
  onClose: () => void;
  onConfirmado: (rankingConfirmado: RankingConvocatoriaDto) => void;
}

export function ConfirmarRankingModal({
  open,
  convocatoriaId,
  ranking,
  codigosPostulacion,
  onClose,
  onConfirmado,
}: ConfirmarRankingModalProps) {
  const [aceptarAdvertenciaDiscrepancias, setAceptarAdvertenciaDiscrepancias] = useState(false);
  const [errorCliente, setErrorCliente] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (open) {
      setAceptarAdvertenciaDiscrepancias(false);
      setErrorCliente(null);
      setErrorServidor(null);
    }
  }, [open, convocatoriaId]);

  const requiereConfirmarAdvertencia = Boolean(ranking?.tieneAdvertenciaDiscrepanciasEnCorte);
  const cantidadDiscrepancias = ranking?.cantidadDiscrepanciasSinRevisarEnCorte ?? 0;

  function manejarCierre() {
    if (enviando) return;
    onClose();
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!ranking) return;

    if (requiereConfirmarAdvertencia && !aceptarAdvertenciaDiscrepancias) {
      setErrorCliente(
        "Debes confirmar expresamente que deseas continuar pese a las discrepancias sin revisar en la línea de corte.",
      );
      setErrorServidor(null);
      return;
    }

    setErrorCliente(null);
    setErrorServidor(null);
    setEnviando(true);

    try {
      const confirmado = await confirmarRankingConvocatoria(convocatoriaId, {
        confirmarConAdvertenciaDiscrepancias: requiereConfirmarAdvertencia
          ? aceptarAdvertenciaDiscrepancias
          : false,
      });
      onConfirmado(confirmado);
      onClose();
    } catch (err) {
      setErrorServidor(err);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={manejarCierre}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Confirmar ranking definitivo"
      subtitle="Esta operación es irreversible y generará automáticamente la Lista de Espera."
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={manejarCierre}
            disabled={enviando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-confirmar-ranking"
            disabled={enviando || (requiereConfirmarAdvertencia && !aceptarAdvertenciaDiscrepancias)}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <CheckCircle2 className="h-3.5 w-3.5" />
            {enviando ? "Confirmando ranking..." : "Confirmar ranking definitivo"}
          </button>
        </>
      }
    >
      <form id="form-confirmar-ranking" onSubmit={manejarEnvio} className="space-y-4">
        <div className="flex items-start gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-3.5 text-xs text-[#9A3412]">
          <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#EA580C]" />
          <div className="space-y-1">
            <p className="font-semibold">Confirmación definitiva e inmutable</p>
            <p className="leading-relaxed">
              Al confirmar, las posiciones del corte quedarán congeladas para adjudicación y las
              postulaciones fuera de cupo ingresarán automáticamente en la Lista de Espera en orden
              estricto de mérito.
            </p>
          </div>
        </div>

        {ranking && (
          <div className="grid grid-cols-3 gap-2.5 text-xs">
            <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
              <span className="text-[11px] text-[#64748B]">Dentro de cupo</span>
              <p className="mt-0.5 font-display text-lg font-bold text-[#0F172A] tabular-nums">
                {ranking.totalDentroDeCupo}
              </p>
            </div>
            <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
              <span className="text-[11px] text-[#64748B]">Lista de espera</span>
              <p className="mt-0.5 font-display text-lg font-bold text-[#0F172A] tabular-nums">
                {ranking.totalListaDeEspera}
              </p>
            </div>
            <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
              <span className="text-[11px] text-[#64748B]">Monto en corte</span>
              <p className="mt-0.5 font-display text-base font-bold text-[#0F172A] tabular-nums">
                {formatearMonedaUsd(ranking.montoTotalDentroDeCupo)}
              </p>
            </div>
          </div>
        )}

        {requiereConfirmarAdvertencia && (
          <div className="space-y-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-xs text-[#92400E]">
            <div className="flex items-start gap-2">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
              <div>
                <p className="font-semibold">
                  {cantidadDiscrepancias === 1 ? "Existe" : "Existen"} {cantidadDiscrepancias}{" "}
                  {cantidadDiscrepancias === 1
                    ? "discrepancia sin revisar"
                    : "discrepancias sin revisar"}{" "}
                  en la línea de corte
                </p>
                <p className="mt-0.5 leading-relaxed">
                  Se recomienda revisar estas alertas en la pestaña de Consolidación antes de
                  confirmar. Si deseas continuar igualmente, confirma expresamente la advertencia.
                </p>
              </div>
            </div>

            <label className="flex cursor-pointer items-start gap-2.5 rounded-lg border border-[#F59E0B]/40 bg-white/80 p-3 text-xs font-medium text-[#78350F]">
              <input
                type="checkbox"
                checked={aceptarAdvertenciaDiscrepancias}
                disabled={enviando}
                onChange={(event) => {
                  setAceptarAdvertenciaDiscrepancias(event.target.checked);
                  if (errorCliente) setErrorCliente(null);
                }}
                className="mt-0.5 h-4 w-4 shrink-0 rounded border-[#D97706] accent-[#F97316]"
              />
              <span>
                Confirmo que tomé conocimiento de{" "}
                {cantidadDiscrepancias === 1
                  ? "la discrepancia sin revisar"
                  : `las ${cantidadDiscrepancias} discrepancias sin revisar`}{" "}
                en la línea de corte y deseo confirmar el ranking definitivo.
              </span>
            </label>
          </div>
        )}

        {errorCliente && <p className="text-xs font-medium text-[#DC2626]">{errorCliente}</p>}

        {errorServidor ? (
          <ProblemAlert error={humanizarErrorRanking(errorServidor, codigosPostulacion)} />
        ) : null}
      </form>
    </Modal>
  );
}
