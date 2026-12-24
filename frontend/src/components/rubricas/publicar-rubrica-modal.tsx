"use client";

import { useEffect, useState } from "react";
import { CheckCircle2, AlertTriangle } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { publicarRubrica } from "@/lib/api/ms-pos/rubricas.service";
import type { RubricaDto } from "@/lib/api/ms-pos/types";

export interface PublicarRubricaModalProps {
  open: boolean;
  onClose: () => void;
  rubrica: RubricaDto;
  onPublished: (rubricaActualizada: RubricaDto) => void;
}

export function PublicarRubricaModal({
  open,
  onClose,
  rubrica,
  onPublished,
}: PublicarRubricaModalProps) {
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [publicando, setPublicando] = useState(false);

  useEffect(() => {
    if (open) setErrorApi(null);
  }, [open]);

  const sumaExacta = Math.abs(rubrica.sumaPesos - 100) < 0.0001;

  async function confirmarPublicacion() {
    setErrorApi(null);
    setPublicando(true);
    try {
      const publicada = await publicarRubrica(rubrica.id);
      onPublished(publicada);
      onClose();
    } catch (err) {
      setErrorApi(err);
    } finally {
      setPublicando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Publicar Rúbrica de Evaluación"
      subtitle="Una vez publicada quedará lista para la etapa de evaluación y se bloqueará automáticamente al iniciar las calificaciones."
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={publicando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="button"
            onClick={confirmarPublicacion}
            disabled={publicando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <CheckCircle2 className="h-4 w-4" />
            {publicando ? "Publicando..." : "Confirmar Publicación"}
          </button>
        </>
      }
    >
      <div className="space-y-4">
        <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

        <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-sm">
          <p className="font-semibold text-[#0F172A]">{rubrica.nombre}</p>
          <div className="mt-2 grid grid-cols-2 gap-3 text-xs text-[#475569]">
            <div>
              <span className="block text-[11px] text-[#64748B]">Criterios configurados</span>
              <span className="font-semibold text-[#0F172A] tabular-nums">
                {rubrica.criterios.length}
              </span>
            </div>
            <div>
              <span className="block text-[11px] text-[#64748B]">Suma de pesos actual</span>
              <span
                className={`font-semibold tabular-nums ${
                  sumaExacta ? "text-[#10B981]" : "text-[#EF4444]"
                }`}
              >
                {rubrica.sumaPesos.toFixed(2)}%
              </span>
            </div>
          </div>
        </div>

        {!sumaExacta && (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#FDE68A] bg-[#FEF3C7] p-3 text-xs text-[#92400E]">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
            <p>
              La suma de pesos actual es <strong>{rubrica.sumaPesos.toFixed(2)}%</strong> (diferencia
              de <strong>{rubrica.diferenciaPara100.toFixed(2)}%</strong>). Para publicar la
              rúbrica, la suma total de pesos debe ser exactamente <strong>100.00%</strong>.
            </p>
          </div>
        )}
      </div>
    </Modal>
  );
}
