"use client";

import { useEffect, useState, type FormEvent } from "react";
import { AlertTriangle, CheckCircle2 } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import {
  formatearPuntaje,
  humanizarErrorRanking,
  LONGITUD_MAX_COMENTARIO_DISCREPANCIA,
  LONGITUD_MIN_COMENTARIO_DISCREPANCIA,
  resolverEtiquetaPostulacion,
  validarComentarioDiscrepancia,
} from "@/components/ranking/ranking-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { revisarDiscrepanciaConsolidacion } from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type { ResultadoConsolidadoDto } from "@/lib/api/ms-pos/types";

export interface RevisarDiscrepanciaModalProps {
  open: boolean;
  resultado: ResultadoConsolidadoDto | null;
  codigosPostulacion: ReadonlyMap<string, string>;
  onClose: () => void;
  onRevisada: (actualizado: ResultadoConsolidadoDto) => void;
}

export function RevisarDiscrepanciaModal({
  open,
  resultado,
  codigosPostulacion,
  onClose,
  onRevisada,
}: RevisarDiscrepanciaModalProps) {
  const [comentario, setComentario] = useState("");
  const [errorCliente, setErrorCliente] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const postulacionIdActual = resultado?.postulacionId ?? null;

  useEffect(() => {
    if (open) {
      setComentario("");
      setErrorCliente(null);
      setErrorServidor(null);
    }
  }, [open, postulacionIdActual]);

  const longitudLimpia = comentario.trim().length;
  const etiquetaPostulacion = resultado
    ? resolverEtiquetaPostulacion(resultado.postulacionId, codigosPostulacion)
    : "Postulación";

  function manejarCierre() {
    if (enviando) return;
    onClose();
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!resultado) return;

    const mensajeValidacion = validarComentarioDiscrepancia(comentario);
    if (mensajeValidacion) {
      setErrorCliente(mensajeValidacion);
      setErrorServidor(null);
      return;
    }

    setErrorCliente(null);
    setErrorServidor(null);
    setEnviando(true);

    try {
      const actualizado = await revisarDiscrepanciaConsolidacion(resultado.postulacionId, {
        comentario: comentario.trim(),
      });
      onRevisada(actualizado);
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
      title="Revisar alerta de discrepancia"
      subtitle={`Postulación ${etiquetaPostulacion}`}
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
            form="form-revisar-discrepancia"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <CheckCircle2 className="h-3.5 w-3.5" />
            {enviando ? "Registrando revisión..." : "Confirmar revisión"}
          </button>
        </>
      }
    >
      <form id="form-revisar-discrepancia" onSubmit={manejarEnvio} className="space-y-4">
        {resultado && (
          <div className="flex items-start gap-2.5 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-3.5 text-xs text-[#92400E]">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
            <div className="space-y-1">
              <p className="font-semibold">Diferencia detectada entre evaluadores</p>
              <p className="leading-relaxed">
                Puntaje consolidado{" "}
                <strong className="tabular-nums">
                  {formatearPuntaje(resultado.puntajeConsolidado)} pts
                </strong>
                , con diferencia de{" "}
                <strong className="tabular-nums">
                  {formatearPuntaje(resultado.diferenciaEntreEvaluadores)} pts
                </strong>{" "}
                frente al umbral de{" "}
                <strong className="tabular-nums">
                  {formatearPuntaje(resultado.umbralDiscrepanciaAplicado)} pts
                </strong>
                .
              </p>
            </div>
          </div>
        )}

        {errorServidor ? (
          <ProblemAlert error={humanizarErrorRanking(errorServidor, codigosPostulacion)} />
        ) : null}

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label
              htmlFor="comentario-revision-discrepancia"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Comentario de revisión <span className="text-[#EF4444]">*</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                longitudLimpia > LONGITUD_MAX_COMENTARIO_DISCREPANCIA ||
                (longitudLimpia > 0 && longitudLimpia < LONGITUD_MIN_COMENTARIO_DISCREPANCIA)
                  ? "font-semibold text-[#DC2626]"
                  : "text-[#64748B]"
              }`}
            >
              {longitudLimpia} / {LONGITUD_MAX_COMENTARIO_DISCREPANCIA}
            </span>
          </div>
          <textarea
            id="comentario-revision-discrepancia"
            rows={4}
            value={comentario}
            disabled={enviando}
            onChange={(event) => {
              setComentario(event.target.value);
              if (errorCliente) setErrorCliente(null);
            }}
            placeholder="Documenta el análisis de la discrepancia entre evaluadores y la conclusión de revisión..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            Obligatorio: entre {LONGITUD_MIN_COMENTARIO_DISCREPANCIA} y{" "}
            {LONGITUD_MAX_COMENTARIO_DISCREPANCIA} caracteres. Quedará registrado para trazabilidad.
          </p>
          {errorCliente && <p className="mt-1.5 text-xs font-medium text-[#DC2626]">{errorCliente}</p>}
        </div>
      </form>
    </Modal>
  );
}
