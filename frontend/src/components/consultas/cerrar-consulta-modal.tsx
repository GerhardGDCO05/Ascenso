"use client";

import { useEffect, useState } from "react";
import { Lock, RefreshCw } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const LONGITUD_MAX_NOTA = 500;

interface CerrarConsultaModalProps {
  open: boolean;
  onClose: () => void;
  asunto: string;
  onConfirmar: (notaInterna: string | null) => Promise<void>;
  errorExterno?: unknown;
  esConflictoVersion?: boolean;
  onActualizarConversacion?: () => void;
  mapaNombresErrores?: ReadonlyMap<string, string>;
}

export function CerrarConsultaModal({
  open,
  onClose,
  asunto,
  onConfirmar,
  errorExterno,
  esConflictoVersion = false,
  onActualizarConversacion,
  mapaNombresErrores,
}: CerrarConsultaModalProps) {
  const [notaInterna, setNotaInterna] = useState("");
  const [cerrando, setCerrando] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    setNotaInterna("");
    setErrorValidacion(null);
  }, [open]);

  async function manejarSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);

    const notaLimpia = notaInterna.trim();
    if (notaLimpia.length > LONGITUD_MAX_NOTA) {
      setErrorValidacion(`La nota interna no puede superar los ${LONGITUD_MAX_NOTA} caracteres.`);
      return;
    }

    setCerrando(true);
    try {
      await onConfirmar(notaLimpia.length > 0 ? notaLimpia : null);
    } finally {
      setCerrando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={cerrando ? () => undefined : onClose}
      eyebrow="CIERRE DE CONSULTA"
      title="Cerrar consulta definitivamente"
      subtitle={`Esta acción finalizará el hilo «${asunto}».`}
      maxWidthClass="max-w-lg"
      footer={
        <div className="flex w-full items-center justify-end gap-2.5">
          <button
            type="button"
            onClick={onClose}
            disabled={cerrando}
            className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#334155] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-cerrar-consulta"
            disabled={cerrando}
            className="inline-flex h-10 items-center gap-2 rounded-lg bg-[#0F172A] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Lock className="h-4 w-4" />
            <span>{cerrando ? "Cerrando..." : "Confirmar cierre"}</span>
          </button>
        </div>
      }
    >
      <form id="form-cerrar-consulta" onSubmit={manejarSubmit} noValidate className="space-y-4">
        <div className="rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-3.5 py-2.5 text-sm text-[#92400E]">
          Al confirmar, la conversación quedará en estado <strong>Cerrada</strong> y en modo solo
          lectura definitivo. Ninguna de las partes podrá enviar nuevos mensajes en este hilo.
        </div>

        {errorValidacion && (
          <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-sm text-[#B91C1C]">
            {errorValidacion}
          </div>
        )}

        {Boolean(errorExterno) && (
          <div className="space-y-2">
            <ProblemAlert
              error={humanizarErrorServidor(errorExterno, mapaNombresErrores ?? new Map())}
              ocultarMetadatosTecnicos
            />
            {esConflictoVersion && onActualizarConversacion && (
              <button
                type="button"
                onClick={onActualizarConversacion}
                className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#334155] hover:bg-[#F8FAFC]"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                <span>Actualizar conversación</span>
              </button>
            )}
          </div>
        )}

        <div className="space-y-1.5">
          <div className="flex items-center justify-between">
            <label
              htmlFor="nota-interna-cierre"
              className="block text-xs font-semibold text-[#334155]"
            >
              Nota interna para el equipo (opcional)
            </label>
            <span className="text-[11px] font-medium text-[#94A3B8]">
              {notaInterna.length} / {LONGITUD_MAX_NOTA}
            </span>
          </div>
          <textarea
            id="nota-interna-cierre"
            rows={3}
            value={notaInterna}
            maxLength={LONGITUD_MAX_NOTA}
            onChange={(event) => setNotaInterna(event.target.value)}
            placeholder="Resume cómo se resolvió la consulta o deja contexto para seguimiento interno..."
            className="w-full resize-y rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
          />
          <p className="text-xs text-[#64748B]">
            Esta nota es confidencial: el postulante o becario no podrá visualizarla.
          </p>
        </div>
      </form>
    </Modal>
  );
}
