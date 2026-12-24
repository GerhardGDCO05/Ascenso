"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { AlertCircle, CalendarClock, XCircle } from "lucide-react";
import { formatearFechaHoraCorta } from "@/components/postulante/postulante-formatters";
import { DateTimePicker } from "@/components/ui/date-time-picker";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { rechazarDocumentoPostulacion } from "@/lib/api/ms-pos/revision-postulaciones.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

export interface RechazarDocumentoModalProps {
  open: boolean;
  onClose: () => void;
  postulacionId: string;
  documentoRequeridoId: string;
  nombreDocumento: string;
  fechaLimiteSubsanacionConvocatoria?: string | null;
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

function obtenerFechaSugeridaInput(maxDate?: Date | null): string {
  if (maxDate) {
    return formatearDatetimeLocal(maxDate);
  }
  const sugerida = new Date(Date.now() + 5 * 24 * 60 * 60 * 1000);
  sugerida.setHours(23, 59, 0, 0);
  return formatearDatetimeLocal(sugerida);
}

export function RechazarDocumentoModal({
  open,
  onClose,
  postulacionId,
  documentoRequeridoId,
  nombreDocumento,
  fechaLimiteSubsanacionConvocatoria,
  mapaNombresErrores,
  onSuccess,
}: RechazarDocumentoModalProps) {
  const [motivo, setMotivo] = useState("");
  const [fechaLimite, setFechaLimite] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const inicioManana = useMemo(() => (open ? obtenerInicioManana() : obtenerInicioManana()), [open]);

  const fechaMaxConvocatoria = useMemo(() => {
    if (!fechaLimiteSubsanacionConvocatoria) return undefined;
    const parsed = new Date(fechaLimiteSubsanacionConvocatoria);
    if (Number.isNaN(parsed.getTime())) return undefined;
    return parsed.getTime() >= inicioManana.getTime() ? parsed : undefined;
  }, [fechaLimiteSubsanacionConvocatoria, inicioManana]);

  useEffect(() => {
    if (!open) return;
    setMotivo("");
    setFechaLimite(obtenerFechaSugeridaInput(fechaMaxConvocatoria));
    setErrorValidacion(null);
    setErrorServidor(null);
  }, [open, documentoRequeridoId, fechaMaxConvocatoria]);

  async function manejarSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const motivoLimpio = motivo.trim();
    if (!motivoLimpio) {
      setErrorValidacion(
        "Explica qué debe corregir el postulante para que sepa exactamente qué documento volver a subir.",
      );
      return;
    }
    if (motivoLimpio.length > 1000) {
      setErrorValidacion("El motivo de rechazo no puede superar los 1000 caracteres.");
      return;
    }

    if (!fechaLimite) {
      setErrorValidacion(
        "Indica una fecha y hora límite para que el postulante disponga de un plazo claro de subsanación.",
      );
      return;
    }

    const fechaObj = new Date(fechaLimite);
    if (Number.isNaN(fechaObj.getTime()) || fechaObj.getTime() < inicioManana.getTime()) {
      setErrorValidacion(
        "La fecha límite debe ser a partir de mañana para darle al postulante al menos un día completo de margen para corregir y volver a subir el archivo.",
      );
      return;
    }

    if (fechaMaxConvocatoria && fechaObj.getTime() > fechaMaxConvocatoria.getTime()) {
      setErrorValidacion(
        `La fecha límite de subsanación no puede superar la fecha límite de la convocatoria (${formatearFechaHoraCorta(fechaLimiteSubsanacionConvocatoria)}).`,
      );
      return;
    }

    setEnviando(true);
    try {
      await rechazarDocumentoPostulacion(postulacionId, documentoRequeridoId, {
        motivoRechazo: motivoLimpio,
        fechaLimiteCorreccion: fechaObj.toISOString(),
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
      eyebrow="Revisión documental"
      title="Rechazar y solicitar subsanación"
      subtitle={`Documento: ${nombreDocumento}`}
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
            form="form-rechazar-documento"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#B91C1C] disabled:opacity-60"
          >
            <XCircle className="h-3.5 w-3.5" />
            {enviando ? "Registrando..." : "Confirmar rechazo"}
          </button>
        </>
      }
    >
      <form id="form-rechazar-documento" noValidate onSubmit={manejarSubmit} className="space-y-4">
        <p className="text-xs leading-relaxed text-[#475569]">
          El postulante recibirá esta observación junto con la fecha límite para cargar una
          versión corregida del archivo.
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
            htmlFor="motivo-rechazo-doc"
            className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
          >
            Motivo del rechazo <span className="text-[#DC2626]">*</span>
          </label>
          <textarea
            id="motivo-rechazo-doc"
            rows={4}
            value={motivo}
            onChange={(e) => setMotivo(e.target.value)}
            maxLength={1000}
            placeholder="Ej.: El documento está cortado en la parte inferior y no se aprecia el sello oficial de la universidad."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
          />
          <p className="mt-1 text-right text-[11px] text-[#94A3B8]">{motivo.length} / 1000</p>
        </div>

        <div>
          <label
            htmlFor="fecha-limite-correccion"
            className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
          >
            <CalendarClock className="h-3.5 w-3.5 text-[#475569]" />
            <span>
              Fecha límite de subsanación <span className="text-[#DC2626]">*</span>
            </span>
          </label>
          <DateTimePicker
            id="fecha-limite-correccion"
            value={fechaLimite}
            onChange={setFechaLimite}
            minDate={inicioManana}
            maxDate={fechaMaxConvocatoria}
            disabled={enviando}
          />
          <p className="mt-1.5 text-[11px] text-[#64748B]">
            {fechaMaxConvocatoria
              ? `Rango permitido: desde mañana hasta el ${formatearFechaHoraCorta(fechaLimiteSubsanacionConvocatoria)} (límite configurado en la convocatoria).`
              : "Disponible a partir de mañana para asegurar al menos un día completo de margen."}
          </p>
        </div>
      </form>
    </Modal>
  );
}
