"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { AlertCircle, CalendarClock, RotateCcw } from "lucide-react";
import { formatearFechaHoraCorta } from "@/components/postulante/postulante-formatters";
import { DateTimePicker } from "@/components/ui/date-time-picker";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { reabrirSubsanacionDocumental } from "@/lib/api/ms-pos/revision-postulaciones.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

export interface ReabrirSubsanacionModalProps {
  open: boolean;
  onClose: () => void;
  postulacionId: string;
  codigoPostulacion: string;
  fechaCierreEvaluacionConvocatoria?: string | null;
  mapaNombresErrores: ReadonlyMap<string, string>;
  onSuccess: () => Promise<void> | void;
}

function formatearDatetimeLocal(fecha: Date): string {
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${fecha.getFullYear()}-${pad(fecha.getMonth() + 1)}-${pad(
    fecha.getDate(),
  )}T${pad(fecha.getHours())}:${pad(fecha.getMinutes())}`;
}

function obtenerInicioManana(): Date {
  const manana = new Date();
  manana.setDate(manana.getDate() + 1);
  manana.setHours(0, 0, 0, 0);
  return manana;
}

function obtenerNuevaFechaSugerida(inicioManana: Date, maxDate?: Date): string {
  const sugerida = new Date(Date.now() + 5 * 24 * 60 * 60 * 1000);
  sugerida.setHours(23, 59, 0, 0);
  if (maxDate && sugerida.getTime() > maxDate.getTime()) {
    return formatearDatetimeLocal(maxDate);
  }
  if (sugerida.getTime() < inicioManana.getTime()) {
    return formatearDatetimeLocal(inicioManana);
  }
  return formatearDatetimeLocal(sugerida);
}

export function ReabrirSubsanacionModal({
  open,
  onClose,
  postulacionId,
  codigoPostulacion,
  fechaCierreEvaluacionConvocatoria,
  mapaNombresErrores,
  onSuccess,
}: ReabrirSubsanacionModalProps) {
  const [justificacion, setJustificacion] = useState("");
  const [nuevaFechaLimite, setNuevaFechaLimite] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const inicioManana = useMemo(() => (open ? obtenerInicioManana() : obtenerInicioManana()), [open]);

  const fechaMaxReapertura = useMemo(() => {
    if (!fechaCierreEvaluacionConvocatoria) return undefined;
    const parsed = new Date(fechaCierreEvaluacionConvocatoria);
    if (Number.isNaN(parsed.getTime())) return undefined;
    return parsed.getTime() >= inicioManana.getTime() ? parsed : undefined;
  }, [fechaCierreEvaluacionConvocatoria, inicioManana]);

  useEffect(() => {
    if (!open) return;
    setJustificacion("");
    setNuevaFechaLimite(obtenerNuevaFechaSugerida(inicioManana, fechaMaxReapertura));
    setErrorValidacion(null);
    setErrorServidor(null);
  }, [open, postulacionId, inicioManana, fechaMaxReapertura]);

  async function manejarSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const texto = justificacion.trim();
    if (texto.length < 10) {
      setErrorValidacion(
        "La justificación debe tener al menos 10 caracteres porque queda registrada en el historial auditado del expediente.",
      );
      return;
    }
    if (texto.length > 1000) {
      setErrorValidacion("La justificación no puede superar los 1000 caracteres.");
      return;
    }

    if (!nuevaFechaLimite) {
      setErrorValidacion("Define la nueva fecha límite para permitir la carga del documento.");
      return;
    }

    const fechaObj = new Date(nuevaFechaLimite);
    if (Number.isNaN(fechaObj.getTime()) || fechaObj.getTime() < inicioManana.getTime()) {
      setErrorValidacion(
        "La nueva fecha límite debe ser a partir de mañana para darle al postulante al menos un día completo de margen para cargar el documento.",
      );
      return;
    }

    if (fechaMaxReapertura && fechaObj.getTime() > fechaMaxReapertura.getTime()) {
      setErrorValidacion(
        `La nueva fecha límite de subsanación no puede superar el cierre de evaluación de la convocatoria (${formatearFechaHoraCorta(fechaCierreEvaluacionConvocatoria)}).`,
      );
      return;
    }

    setEnviando(true);
    try {
      await reabrirSubsanacionDocumental(postulacionId, {
        justificacion: texto,
        nuevaFechaLimiteCorreccion: fechaObj.toISOString(),
      });
      await onSuccess();
      onClose();
    } catch (error) {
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
      eyebrow="Excepción auditada"
      title="Reabrir plazo de subsanación"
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
            form="form-reabrir-subsanacion"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
          >
            <RotateCcw className="h-3.5 w-3.5" />
            {enviando ? "Reabriendo..." : "Reabrir plazo"}
          </button>
        </>
      }
    >
      <form
        id="form-reabrir-subsanacion"
        noValidate
        onSubmit={manejarSubmit}
        className="space-y-4"
      >
        <p className="text-xs leading-relaxed text-[#475569]">
          Esta acción habilita nuevamente al postulante para corregir documentos con plazo
          vencido o marcados como no subsanados. La justificación quedará registrada en el
          historial del expediente.
        </p>

        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorServidor(null)}
        />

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
            htmlFor="justificacion-reapertura"
            className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
          >
            Justificación de la reapertura <span className="text-[#DC2626]">*</span>
          </label>
          <textarea
            id="justificacion-reapertura"
            rows={4}
            value={justificacion}
            onChange={(e) => setJustificacion(e.target.value)}
            maxLength={1000}
            placeholder="Describe el motivo por el cual se otorga una prórroga excepcional al postulante..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
          />
          <p className="mt-1 flex justify-between text-[11px] text-[#64748B]">
            <span>Mínimo 10 caracteres.</span>
            <span className="text-[#94A3B8]">{justificacion.length} / 1000</span>
          </p>
        </div>

        <div>
          <label
            htmlFor="nueva-fecha-limite-reapertura"
            className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
          >
            <CalendarClock className="h-3.5 w-3.5 text-[#475569]" />
            <span>
              Nueva fecha límite <span className="text-[#DC2626]">*</span>
            </span>
          </label>
          <DateTimePicker
            id="nueva-fecha-limite-reapertura"
            value={nuevaFechaLimite}
            onChange={setNuevaFechaLimite}
            minDate={inicioManana}
            maxDate={fechaMaxReapertura}
            disabled={enviando}
          />
          <p className="mt-1.5 text-[11px] text-[#64748B]">
            {fechaMaxReapertura
              ? `Rango permitido: desde mañana hasta el ${formatearFechaHoraCorta(fechaCierreEvaluacionConvocatoria)} (cierre de evaluación de la convocatoria).`
              : "Disponible a partir de mañana para asegurar al menos un día completo de prórroga."}
          </p>
        </div>
      </form>
    </Modal>
  );
}
