"use client";

import { useEffect, useState, type FormEvent } from "react";
import { CheckCircle2, ShieldAlert, ShieldCheck } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { autorizarExcepcionEvaluadorUnico } from "@/lib/api/ms-pos/asignaciones.service";
import type { ExcepcionEvaluadorUnicoDto } from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora, truncarGuid } from "@/lib/api/ms-prg/formatters";
import { formatearNombreRol } from "@/lib/auth/token";

export interface ExcepcionEvaluadorUnicoPanelProps {
  postulacionIdSugerida?: string;
  onAuthorized?: (excepcion: ExcepcionEvaluadorUnicoDto) => void;
}

const MIN_JUSTIFICACION = 10;
const MAX_JUSTIFICACION = 1000;

export function ExcepcionEvaluadorUnicoPanel({
  postulacionIdSugerida,
  onAuthorized,
}: ExcepcionEvaluadorUnicoPanelProps) {
  const [postulacionId, setPostulacionId] = useState(postulacionIdSugerida ?? "");
  const [justificacion, setJustificacion] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [modalConfirmarAbierto, setModalConfirmarAbierto] = useState(false);
  const [autorizando, setAutorizando] = useState(false);
  const [comprobante, setComprobante] = useState<ExcepcionEvaluadorUnicoDto | null>(null);

  useEffect(() => {
    if (postulacionIdSugerida && esGuidValido(postulacionIdSugerida)) {
      setPostulacionId(postulacionIdSugerida);
    }
  }, [postulacionIdSugerida]);

  const longitudLimpia = justificacion.trim().length;

  function abrirConfirmacion(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const postTrim = postulacionId.trim();
    const justTrim = justificacion.trim();

    if (!esGuidValido(postTrim)) {
      setErrorValidacion("Ingresa un UUID válido de Postulación en estado EN_EVALUACION.");
      return;
    }
    if (justTrim.length < MIN_JUSTIFICACION) {
      setErrorValidacion(
        `La justificación obligatoria debe contener al menos ${MIN_JUSTIFICACION} caracteres.`,
      );
      return;
    }
    if (justTrim.length > MAX_JUSTIFICACION) {
      setErrorValidacion(
        `La justificación no puede superar los ${MAX_JUSTIFICACION} caracteres.`,
      );
      return;
    }

    setModalConfirmarAbierto(true);
  }

  async function confirmarAutorizacion() {
    setErrorApi(null);
    setAutorizando(true);
    try {
      const resultado = await autorizarExcepcionEvaluadorUnico(postulacionId.trim(), {
        justificacion: justificacion.trim(),
      });
      setComprobante(resultado);
      setJustificacion("");
      setModalConfirmarAbierto(false);
      onAuthorized?.(resultado);
    } catch (err) {
      setErrorApi(err);
    } finally {
      setAutorizando(false);
    }
  }

  return (
    <section className="rounded-xl border border-[#FED7AA] bg-white p-5 shadow-xs">
      <div className="flex flex-col gap-2 border-b border-[#F1F5F9] pb-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            RF-06 · HU 6.3 · Exclusivo Dirección
          </span>
          <h3 className="font-display text-lg font-bold text-[#0F172A]">
            Autorizar Excepción de Evaluador Único
          </h3>
          <p className="text-xs text-[#64748B]">
            Habilita excepcionalmente la asignación y consolidación con <strong>1 solo evaluador</strong>{" "}
            para una Postulación en estado <code>EN_EVALUACION</code> con justificación auditable.
          </p>
        </div>

        <Badge variant="primary" dot>
          Rol: {formatearNombreRol("DIRECCION")}
        </Badge>
      </div>

      <form onSubmit={abrirConfirmacion} className="mt-4 space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        {!modalConfirmarAbierto && (
          <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />
        )}

        {comprobante && (
          <div className="rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] p-4 text-xs text-[#166534]">
            <div className="flex items-center gap-2 font-semibold">
              <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
              Excepción de Evaluador Único autorizada correctamente
            </div>
            <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  ID Excepción
                </span>
                <code className="font-mono font-semibold">{truncarGuid(comprobante.id)}</code>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  Postulación
                </span>
                <code className="font-mono font-semibold">
                  {truncarGuid(comprobante.postulacionId)}
                </code>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  Fecha de Autorización
                </span>
                <span className="font-semibold">
                  {formatearFechaHora(comprobante.fechaAutorizacion)}
                </span>
              </div>
            </div>
            <p className="mt-2 border-t border-[#BBF7D0] pt-2 leading-relaxed">
              <strong>Justificación registrada:</strong> {comprobante.justificacion}
            </p>
          </div>
        )}

        <div>
          <label
            htmlFor="excepcion-postulacion-id"
            className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
          >
            Identificador de Postulación (UUID) <span className="text-[#EF4444]">*</span>
          </label>
          <input
            id="excepcion-postulacion-id"
            type="text"
            value={postulacionId}
            onChange={(e) => {
              setPostulacionId(e.target.value);
              setErrorValidacion(null);
            }}
            placeholder="UUID de la postulación en estado EN_EVALUACION"
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
          />
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label
              htmlFor="excepcion-justificacion"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Justificación obligatoria <span className="text-[#EF4444]">*</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                longitudLimpia >= MIN_JUSTIFICACION && longitudLimpia <= MAX_JUSTIFICACION
                  ? "font-medium text-[#10B981]"
                  : "text-[#64748B]"
              }`}
            >
              {longitudLimpia}/{MAX_JUSTIFICACION} caracteres (mín. {MIN_JUSTIFICACION})
            </span>
          </div>
          <textarea
            id="excepcion-justificacion"
            rows={3}
            maxLength={MAX_JUSTIFICACION}
            value={justificacion}
            onChange={(e) => {
              setJustificacion(e.target.value);
              setErrorValidacion(null);
            }}
            placeholder="Explica la causa excepcional (ej. conflictos de interés declarados por el resto del comité o disponibilidad única de especialista en el área)."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="inline-flex items-center gap-1.5 text-[11px] text-[#64748B]">
            <ShieldAlert className="h-3.5 w-3.5 text-[#F97316]" />
            Esta decisión queda registrada para auditoría y no puede autorizarse si el decisor tiene
            un conflicto de interés declarado.
          </p>

          <button
            type="submit"
            className="inline-flex items-center gap-2 rounded-lg bg-[#0F172A] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#1E293B]"
          >
            <ShieldCheck className="h-4 w-4 text-[#F97316]" />
            Autorizar Excepción de Evaluador Único
          </button>
        </div>
      </form>

      {/* Modal de confirmación explícita */}
      <Modal
        open={modalConfirmarAbierto}
        onClose={() => setModalConfirmarAbierto(false)}
        eyebrow="Confirmación auditable · HU 6.3"
        title="Confirmar Excepción de Evaluador Único"
        subtitle="Esta autorización quedará registrada permanentemente y habilitará la asignación con 1 solo evaluador."
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalConfirmarAbierto(false)}
              disabled={autorizando}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={confirmarAutorizacion}
              disabled={autorizando}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
            >
              <ShieldCheck className="h-4 w-4" />
              {autorizando ? "Autorizando..." : "Confirmar Autorización"}
            </button>
          </>
        }
      >
        <div className="space-y-3.5">
          <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
            <p className="text-[#64748B]">
              Postulación:{" "}
              <code className="font-mono font-semibold text-[#0F172A]">{postulacionId.trim()}</code>
            </p>
            <p className="mt-2 font-semibold text-[#0F172A]">Justificación:</p>
            <p className="mt-1 leading-relaxed text-[#334155]">{justificacion.trim()}</p>
          </div>
        </div>
      </Modal>
    </section>
  );
}
