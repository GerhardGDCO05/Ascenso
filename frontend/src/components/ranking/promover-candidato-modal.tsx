"use client";

import { useEffect, useState, type FormEvent } from "react";
import { ArrowUpCircle, CheckCircle2 } from "lucide-react";
import {
  badgeEstadoListaEspera,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import {
  formatearMonedaUsd,
  humanizarErrorRanking,
  LONGITUD_MAX_MOTIVO_PROMOCION,
  resolverEtiquetaPostulacion,
  validarMotivoOpcionalListaEspera,
} from "@/components/ranking/ranking-utils";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  promoverEntradaListaEspera,
  promoverSiguienteCandidatoListaEspera,
} from "@/lib/api/ms-pos/lista-espera.service";
import type { EntradaListaEsperaDto, PromocionListaEsperaDto } from "@/lib/api/ms-pos/types";

export interface PromoverCandidatoModalProps {
  open: boolean;
  convocatoriaId: string;
  modo: "siguiente" | "entrada";
  entradaObjetivo: EntradaListaEsperaDto | null;
  codigosPostulacion: ReadonlyMap<string, string>;
  onClose: () => void;
  onPromovida: (promocion: PromocionListaEsperaDto) => void;
}

export function PromoverCandidatoModal({
  open,
  convocatoriaId,
  modo,
  entradaObjetivo,
  codigosPostulacion,
  onClose,
  onPromovida,
}: PromoverCandidatoModalProps) {
  const [motivoPromocion, setMotivoPromocion] = useState("");
  const [errorCliente, setErrorCliente] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const claveObjetivo = `${modo}:${entradaObjetivo?.id ?? "siguiente"}`;

  useEffect(() => {
    if (open) {
      setMotivoPromocion("");
      setErrorCliente(null);
      setErrorServidor(null);
    }
  }, [open, convocatoriaId, claveObjetivo]);

  const longitudLimpia = motivoPromocion.trim().length;
  const estadoMeta = entradaObjetivo ? badgeEstadoListaEspera(entradaObjetivo.estado) : null;
  const etiquetaObjetivo = entradaObjetivo
    ? resolverEtiquetaPostulacion(entradaObjetivo.postulacionId, codigosPostulacion)
    : null;

  function manejarCierre() {
    if (enviando) return;
    onClose();
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    const errorValidacion = validarMotivoOpcionalListaEspera(
      motivoPromocion,
      LONGITUD_MAX_MOTIVO_PROMOCION,
      "motivo de promoción",
    );
    if (errorValidacion) {
      setErrorCliente(errorValidacion);
      setErrorServidor(null);
      return;
    }

    setErrorCliente(null);
    setErrorServidor(null);
    setEnviando(true);

    try {
      const payload = { motivoPromocion: motivoPromocion.trim() || undefined };
      const resultado =
        modo === "entrada" && entradaObjetivo
          ? await promoverEntradaListaEspera(convocatoriaId, entradaObjetivo.id, payload)
          : await promoverSiguienteCandidatoListaEspera(convocatoriaId, payload);

      onPromovida(resultado);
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
      title={
        modo === "siguiente"
          ? "Promover siguiente candidato en orden"
          : "Promover candidato de lista de espera"
      }
      subtitle="Se verificará disponibilidad vigente de cupos y presupuesto antes de habilitar la adjudicación."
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
            form="form-promover-candidato"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <CheckCircle2 className="h-3.5 w-3.5" />
            {enviando ? "Verificando y promoviendo..." : "Confirmar promoción"}
          </button>
        </>
      }
    >
      <form id="form-promover-candidato" onSubmit={manejarEnvio} className="space-y-4">
        {entradaObjetivo ? (
          <div className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4 text-xs">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <ArrowUpCircle className="h-4 w-4 shrink-0 text-[#EA580C]" />
                <span className="font-mono font-semibold text-[#0F172A]">{etiquetaObjetivo}</span>
              </div>
              {estadoMeta && (
                <Badge variant={estadoMeta.variant} dot>
                  {estadoMeta.label}
                </Badge>
              )}
            </div>
            <div className="mt-2.5 flex flex-wrap items-center gap-4 text-[#7C2D12] tabular-nums">
              <span>
                Posición en lista: <strong>#{entradaObjetivo.posicionOrden}</strong>
              </span>
              <span>
                Monto estimado:{" "}
                <strong>{formatearMonedaUsd(entradaObjetivo.montoEstimadoBecaSnapshot)}</strong>
              </span>
            </div>
          </div>
        ) : (
          <div className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-3.5 text-xs leading-relaxed text-[#7C2D12]">
            El sistema seleccionará y promoverá automáticamente al siguiente candidato pendiente en
            estricto orden de la lista de espera.
          </div>
        )}

        {errorServidor ? (
          <ProblemAlert error={humanizarErrorRanking(errorServidor, codigosPostulacion)} />
        ) : null}

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label
              htmlFor="motivo-promocion-lista"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Motivo de promoción{" "}
              <span className="font-normal text-[#64748B]">(Opcional)</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                longitudLimpia > LONGITUD_MAX_MOTIVO_PROMOCION
                  ? "font-semibold text-[#DC2626]"
                  : "text-[#64748B]"
              }`}
            >
              {longitudLimpia} / {LONGITUD_MAX_MOTIVO_PROMOCION}
            </span>
          </div>
          <textarea
            id="motivo-promocion-lista"
            rows={3}
            value={motivoPromocion}
            disabled={enviando}
            onChange={(event) => {
              setMotivoPromocion(event.target.value);
              if (errorCliente) setErrorCliente(null);
            }}
            placeholder="Ejemplo: Reasignación por vacante confirmada en la convocatoria vigente..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            Máximo {LONGITUD_MAX_MOTIVO_PROMOCION} caracteres. Al completarse, la postulación
            quedará habilitada para adjudicación.
          </p>
          {errorCliente && <p className="mt-1.5 text-xs font-medium text-[#DC2626]">{errorCliente}</p>}
        </div>
      </form>
    </Modal>
  );
}
