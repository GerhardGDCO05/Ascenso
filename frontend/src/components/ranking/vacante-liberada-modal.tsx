"use client";

import { useEffect, useState, type FormEvent } from "react";
import { Info, UserPlus } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import {
  humanizarErrorRanking,
  LONGITUD_MAX_MOTIVO_VACANTE,
  validarMotivoOpcionalListaEspera,
} from "@/components/ranking/ranking-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { registrarVacanteLiberada } from "@/lib/api/ms-pos/lista-espera.service";
import type { EntradaListaEsperaDto } from "@/lib/api/ms-pos/types";

export interface VacanteLiberadaModalProps {
  open: boolean;
  convocatoriaId: string;
  codigosPostulacion: ReadonlyMap<string, string>;
  onClose: () => void;
  onRegistrada: (entradaActualizada: EntradaListaEsperaDto) => void;
}

export function VacanteLiberadaModal({
  open,
  convocatoriaId,
  codigosPostulacion,
  onClose,
  onRegistrada,
}: VacanteLiberadaModalProps) {
  const [motivoVacante, setMotivoVacante] = useState("");
  const [errorCliente, setErrorCliente] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (open) {
      setMotivoVacante("");
      setErrorCliente(null);
      setErrorServidor(null);
    }
  }, [open, convocatoriaId]);

  const longitudLimpia = motivoVacante.trim().length;

  function manejarCierre() {
    if (enviando) return;
    onClose();
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    const errorValidacion = validarMotivoOpcionalListaEspera(
      motivoVacante,
      LONGITUD_MAX_MOTIVO_VACANTE,
      "motivo de vacante liberada",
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
      const actualizada = await registrarVacanteLiberada(convocatoriaId, {
        motivoVacante: motivoVacante.trim() || undefined,
      });
      onRegistrada(actualizada);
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
      title="Registrar vacante liberada"
      subtitle="Habilita automáticamente al siguiente candidato en espera como elegible por vacante."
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
            form="form-vacante-liberada"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <UserPlus className="h-3.5 w-3.5" />
            {enviando ? "Registrando vacante..." : "Registrar vacante"}
          </button>
        </>
      }
    >
      <form id="form-vacante-liberada" onSubmit={manejarEnvio} className="space-y-4">
        <div className="flex items-start gap-2 rounded-xl border border-[#DBEAFE] bg-[#EFF6FF] p-3.5 text-xs leading-relaxed text-[#1E40AF]">
          <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
          <span>
            Al registrar una vacante liberada, el siguiente candidato en estado{" "}
            <strong>En espera</strong> pasará automáticamente a{" "}
            <strong>Elegible por vacante</strong> respetando el orden estricto de la lista.
          </span>
        </div>

        {errorServidor ? (
          <ProblemAlert error={humanizarErrorRanking(errorServidor, codigosPostulacion)} />
        ) : null}

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label
              htmlFor="motivo-vacante-liberada"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Motivo operativo{" "}
              <span className="font-normal text-[#64748B]">(Opcional)</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                longitudLimpia > LONGITUD_MAX_MOTIVO_VACANTE
                  ? "font-semibold text-[#DC2626]"
                  : "text-[#64748B]"
              }`}
            >
              {longitudLimpia} / {LONGITUD_MAX_MOTIVO_VACANTE}
            </span>
          </div>
          <textarea
            id="motivo-vacante-liberada"
            rows={3}
            value={motivoVacante}
            disabled={enviando}
            onChange={(event) => {
              setMotivoVacante(event.target.value);
              if (errorCliente) setErrorCliente(null);
            }}
            placeholder="Ejemplo: Rechazo formal de carta de otorgamiento o liberación de cupo..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            Motivo operativo de registro para trazabilidad de la acción; este texto no se muestra
            como columna en la tabla de lista de espera.
          </p>
          {errorCliente && <p className="mt-1.5 text-xs font-medium text-[#DC2626]">{errorCliente}</p>}
        </div>
      </form>
    </Modal>
  );
}
