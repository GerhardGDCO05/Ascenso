"use client";

import { useEffect, useState, type FormEvent } from "react";
import { AlertCircle, RefreshCw, ShieldCheck } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { anularElegibilidadPostulacion } from "@/lib/api/ms-pos/revision-postulaciones.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";

export interface AnularElegibilidadModalProps {
  open: boolean;
  onClose: () => void;
  postulacionId: string;
  codigoPostulacion: string;
  versionActual: number;
  mapaNombresErrores: ReadonlyMap<string, string>;
  onSuccess: () => Promise<void> | void;
  onRecargarExpediente: () => Promise<void> | void;
}

export function AnularElegibilidadModal({
  open,
  onClose,
  postulacionId,
  codigoPostulacion,
  versionActual,
  mapaNombresErrores,
  onSuccess,
  onRecargarExpediente,
}: AnularElegibilidadModalProps) {
  const [justificacion, setJustificacion] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [esConflictoVersion, setEsConflictoVersion] = useState(false);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (!open) return;
    setJustificacion("");
    setErrorValidacion(null);
    setErrorServidor(null);
    setEsConflictoVersion(false);
  }, [open, postulacionId]);

  async function manejarSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);
    setEsConflictoVersion(false);

    const texto = justificacion.trim();
    if (texto.length < 10) {
      setErrorValidacion(
        "La justificación debe tener al menos 10 caracteres porque se conserva de forma permanente en la auditoría del dictamen.",
      );
      return;
    }

    setEnviando(true);
    try {
      await anularElegibilidadPostulacion(postulacionId, {
        justificacion: texto,
        versionEsperada: versionActual,
      });
      await onSuccess();
      onClose();
    } catch (error) {
      if (error instanceof ApiProblemError && error.status === 409) {
        setEsConflictoVersion(true);
      }
      setErrorServidor(error);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={() => {
        if (!enviando) onClose();
      }}
      eyebrow="Decisión excepcional"
      title="Anular dictamen de no elegibilidad"
      subtitle={`Expediente ${codigoPostulacion}`}
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            disabled={enviando}
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-50"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-anular-elegibilidad"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#EA580C] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#C2410C] disabled:opacity-60"
          >
            <ShieldCheck className="h-3.5 w-3.5" />
            {enviando ? "Aplicando..." : "Confirmar anulación"}
          </button>
        </>
      }
    >
      <form
        id="form-anular-elegibilidad"
        noValidate
        onSubmit={manejarSubmit}
        className="space-y-4"
      >
        <div className="rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-3 text-xs leading-relaxed text-[#9A3412]">
          <p className="font-semibold">Responsabilidad auditada</p>
          <p className="mt-1">
            Esta excepción revierte el dictamen automático de no elegibilidad y permite que el
            expediente continúe en revisión o evaluación. Se requiere verificación en dos pasos
            (2FA) activa en tu sesión para autorizar esta excepción.
          </p>
        </div>

        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => {
            setErrorServidor(null);
            setEsConflictoVersion(false);
          }}
        />

        {esConflictoVersion && (
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-3.5 py-2.5 text-xs text-[#92400E]">
            <span>
              El expediente fue actualizado mientras lo revisabas. Recárgalo para ver su estado
              más reciente antes de intentar nuevamente.
            </span>
            <button
              type="button"
              onClick={async () => {
                await onRecargarExpediente();
                onClose();
              }}
              className="inline-flex items-center gap-1 font-semibold underline underline-offset-2 hover:text-[#78350F]"
            >
              <RefreshCw className="h-3 w-3" />
              Recargar expediente
            </button>
          </div>
        )}

        {errorValidacion && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs text-[#991B1B]"
          >
            <AlertCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
            <span>{errorValidacion}</span>
          </div>
        )}

        <div>
          <label
            htmlFor="justificacion-anulacion"
            className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
          >
            Justificación detallada <span className="text-[#DC2626]">*</span>
          </label>
          <textarea
            id="justificacion-anulacion"
            rows={4}
            value={justificacion}
            onChange={(e) => setJustificacion(e.target.value)}
            maxLength={1000}
            placeholder="Indica el fundamento institucional o evidencia que respalda esta excepción..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            Mínimo 10 caracteres. El dictamen original se conserva en el historial para fines de
            auditoría.
          </p>
        </div>
      </form>
    </Modal>
  );
}
