"use client";

import { AlertTriangle, Lock, Send } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { formatearPuntaje } from "@/components/evaluaciones/evaluaciones-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";

export interface ConfirmarEnvioModalProps {
  open: boolean;
  onClose: () => void;
  onConfirm: () => Promise<void>;
  enviando: boolean;
  error: unknown;
  onDismissError: () => void;
  nombreRubrica: string;
  referenciaPostulacion: string;
  criteriosCalificados: number;
  totalCriterios: number;
  puntajeEstimado: number;
}

export function ConfirmarEnvioModal({
  open,
  onClose,
  onConfirm,
  enviando,
  error,
  onDismissError,
  nombreRubrica,
  referenciaPostulacion,
  criteriosCalificados,
  totalCriterios,
  puntajeEstimado,
}: ConfirmarEnvioModalProps) {
  return (
    <Modal
      open={open}
      onClose={() => {
        if (!enviando) {
          onClose();
        }
      }}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Confirmar envío de Evaluación Definitiva"
      subtitle="Revisa el resumen antes de registrar de manera definitiva tus puntuaciones y comentarios."
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            disabled={enviando}
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
          >
            Cancelar y seguir editando
          </button>
          <button
            type="button"
            disabled={enviando}
            onClick={() => void onConfirm()}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Send className="h-3.5 w-3.5" />
            {enviando ? "Enviando evaluación..." : "Confirmar envío definitivo"}
          </button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] p-3.5 text-xs text-[#92400E]">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
          <div className="space-y-1">
            <p className="font-semibold">Esta acción no se puede deshacer</p>
            <p className="leading-relaxed">
              Al confirmar, primero se guardará el borrador actual y luego se enviará como{" "}
              <strong>Evaluación Definitiva</strong>. A partir de ese momento las puntuaciones y
              comentarios quedarán en modo de solo lectura y no podrán modificarse.
            </p>
          </div>
        </div>

        <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <dl className="grid grid-cols-1 gap-3 text-xs sm:grid-cols-2">
            <div>
              <dt className="text-[#64748B]">Referencia de la postulación</dt>
              <dd className="mt-0.5 font-mono font-semibold text-[#0F172A]">
                {referenciaPostulacion}
              </dd>
            </div>
            <div>
              <dt className="text-[#64748B]">Rúbrica de Evaluación</dt>
              <dd className="mt-0.5 font-semibold text-[#0F172A]">{nombreRubrica}</dd>
            </div>
            <div>
              <dt className="text-[#64748B]">Criterios calificados</dt>
              <dd className="mt-0.5 font-semibold text-[#0F172A]">
                {criteriosCalificados} de {totalCriterios} criterios
              </dd>
            </div>
            <div>
              <dt className="text-[#64748B]">Puntaje ponderado estimado</dt>
              <dd className="mt-0.5 font-display text-base font-bold text-[#EA580C] tabular-nums">
                {formatearPuntaje(puntajeEstimado)} / 100.00
              </dd>
            </div>
          </dl>

          <p className="mt-3 flex items-center gap-1.5 border-t border-[#E2E8F0] pt-2.5 text-[11px] text-[#64748B]">
            <Lock className="h-3.5 w-3.5 shrink-0 text-[#94A3B8]" />
            El puntaje oficial definitivo será calculado y sellado por el servidor al completar el
            envío.
          </p>
        </div>

        <ProblemAlert error={error} onDismiss={onDismissError} ocultarMetadatosTecnicos />
      </div>
    </Modal>
  );
}
