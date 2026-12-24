"use client";

import { useEffect, useState } from "react";
import { AlertTriangle, ArrowRight, ShieldCheck } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { activarPeriodoAcademico } from "@/lib/api/ms-plt/periodos-academicos.service";
import type {
  PeriodoAcademicoDto,
  ResultadoActivacionPeriodoDto,
} from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const MAPA_NOMBRES_VACIO = new Map<string, string>();

export interface ActivarPeriodoModalProps {
  open: boolean;
  onClose: () => void;
  periodoEntrante: PeriodoAcademicoDto | null;
  periodoSaliente: PeriodoAcademicoDto | null;
  onActivado: (resultado: ResultadoActivacionPeriodoDto) => void;
}

export function ActivarPeriodoModal({
  open,
  onClose,
  periodoEntrante,
  periodoSaliente,
  onActivado,
}: ActivarPeriodoModalProps) {
  const [confirmado, setConfirmado] = useState(false);
  const [activando, setActivando] = useState(false);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setConfirmado(false);
    setErrorServidor(null);
  }, [open, periodoEntrante]);

  if (!periodoEntrante) {
    return null;
  }

  async function manejarConfirmacion() {
    if (!periodoEntrante || !confirmado) return;

    setActivando(true);
    setErrorServidor(null);
    try {
      const resultado = await activarPeriodoAcademico(periodoEntrante.id, {
        confirmacionExplicita: true,
        versionEntrante: periodoEntrante.version,
        versionSaliente: periodoSaliente?.version ?? null,
      });
      onActivado(resultado);
      onClose();
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setActivando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={activando ? () => undefined : onClose}
      title={`Activar Periodo Académico ${periodoEntrante.codigo}`}
      subtitle="Transición manual atómica controlada por Dirección. Requiere sesión autenticada con 2FA."
      eyebrow="Doble Confirmación Requerida"
      maxWidthClass="max-w-2xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={activando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="button"
            onClick={manejarConfirmacion}
            disabled={!confirmado || activando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
          >
            {activando ? "Activando..." : "Confirmar activación"}
          </button>
        </>
      }
    >
      <div className="space-y-4">
        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, MAPA_NOMBRES_VACIO)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorServidor(null)}
        />

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
              Periodo saliente
            </p>
            {periodoSaliente ? (
              <>
                <p className="mt-1.5 font-display text-lg font-bold text-[#0F172A] tabular-nums">
                  {periodoSaliente.codigo}
                </p>
                <p className="text-xs text-[#475569]">{periodoSaliente.nombre}</p>
                <div className="mt-3 flex flex-wrap items-center gap-1.5">
                  <Badge variant="success" dot>
                    Vigente
                  </Badge>
                  <ArrowRight className="h-3.5 w-3.5 text-[#64748B]" />
                  <Badge variant="neutral">Finalizado</Badge>
                </div>
                <p className="mt-2.5 text-[11px] leading-relaxed text-[#64748B]">
                  Pasará a histórico de solo lectura y <strong>no podrá revertirse</strong> a
                  vigente.
                </p>
              </>
            ) : (
              <p className="mt-2 text-xs text-[#64748B]">
                No existe un periodo vigente previo; este será el primer periodo activo del
                calendario.
              </p>
            )}
          </div>

          <div className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4">
            <p className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
              Nuevo periodo vigente
            </p>
            <p className="mt-1.5 font-display text-lg font-bold text-[#0F172A] tabular-nums">
              {periodoEntrante.codigo}
            </p>
            <p className="text-xs text-[#475569]">{periodoEntrante.nombre}</p>
            <div className="mt-3 flex flex-wrap items-center gap-1.5">
              <Badge variant="info" dot>
                Programado
              </Badge>
              <ArrowRight className="h-3.5 w-3.5 text-[#EA580C]" />
              <Badge variant="success" dot>
                Vigente
              </Badge>
            </div>
            <p className="mt-2.5 text-[11px] leading-relaxed text-[#9A3412]">
              Orden #{periodoEntrante.ordenSecuencia} · {periodoEntrante.fechaInicio} al{" "}
              {periodoEntrante.fechaFin}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#DBEAFE]/60 px-4 py-3 text-xs text-[#1E40AF]">
          <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0" />
          <p className="leading-relaxed">
            <strong>Continuidad operativa garantizada:</strong> las renovaciones en trámite,
            reportes académicos tardíos y desembolsos programados del periodo anterior conservan su
            propio ciclo de vida y continuarán sin cancelaciones ni bloqueos.
          </p>
        </div>

        <div className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7]/60 px-4 py-3">
          <label className="flex cursor-pointer items-start gap-3 text-xs text-[#92400E]">
            <input
              type="checkbox"
              checked={confirmado}
              onChange={(e) => setConfirmado(e.target.checked)}
              disabled={activando}
              className="mt-0.5 h-4 w-4 rounded border-[#D97706] accent-[#F97316]"
            />
            <span className="leading-relaxed">
              <AlertTriangle className="mr-1 inline h-3.5 w-3.5 align-text-top text-[#D97706]" />
              Confirmo que deseo activar manualmente el periodo{" "}
              <strong>{periodoEntrante.codigo}</strong> como vigente
              {periodoSaliente ? (
                <>
                  {" "}
                  y cerrar <strong>{periodoSaliente.codigo}</strong> como finalizado de forma
                  irreversible
                </>
              ) : null}
              .
            </span>
          </label>
        </div>
      </div>
    </Modal>
  );
}
