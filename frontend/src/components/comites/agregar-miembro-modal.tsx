"use client";

import { useEffect, useState, type FormEvent } from "react";
import { UserCheck, UserPlus } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { agregarMiembroComite } from "@/lib/api/ms-pos/comites.service";
import type { ComiteEvaluadorDto, TipoEvaluador } from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export interface AgregarMiembroModalProps {
  open: boolean;
  onClose: () => void;
  comiteId: string;
  nombreComite: string;
  usuarioActualId?: string;
  onAdded: (comiteActualizado: ComiteEvaluadorDto) => void;
}

export function AgregarMiembroModal({
  open,
  onClose,
  comiteId,
  nombreComite,
  usuarioActualId,
  onAdded,
}: AgregarMiembroModalProps) {
  const [usuarioEvaluadorId, setUsuarioEvaluadorId] = useState("");
  const [tipo, setTipo] = useState<TipoEvaluador>("INTERNO");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const usuarioActualValido = Boolean(usuarioActualId && esGuidValido(usuarioActualId));

  useEffect(() => {
    if (!open) return;
    setErrorValidacion(null);
    setErrorApi(null);
    setUsuarioEvaluadorId("");
    setTipo("INTERNO");
  }, [open]);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const evaluadorTrim = usuarioEvaluadorId.trim();
    if (!esGuidValido(evaluadorTrim)) {
      setErrorValidacion("Ingresa un UUID válido para el Miembro del Comité.");
      return;
    }

    setGuardando(true);
    try {
      const actualizado = await agregarMiembroComite(comiteId, {
        usuarioEvaluadorId: evaluadorTrim,
        tipo,
      });
      onAdded(actualizado);
      onClose();
    } catch (err) {
      setErrorApi(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="RF-06 · HU 6.1"
      title="Agregar Miembro del Comité"
      subtitle={`Incorpora un Evaluador Interno o Externo a "${nombreComite}".`}
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-agregar-miembro"
            disabled={guardando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <UserPlus className="h-4 w-4" />
            {guardando ? "Agregando..." : "Agregar Miembro"}
          </button>
        </>
      }
    >
      <form id="form-agregar-miembro" onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label
              htmlFor="miembro-usuario-id"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Identificador del Evaluador (UUID) <span className="text-[#EF4444]">*</span>
            </label>
            {usuarioActualValido && usuarioActualId && (
              <button
                type="button"
                onClick={() => setUsuarioEvaluadorId(usuarioActualId)}
                className="inline-flex items-center gap-1 text-[11px] font-medium text-[#EA580C] hover:underline"
              >
                <UserCheck className="h-3 w-3" />
                Usar mi usuario actual
              </button>
            )}
          </div>
          <input
            id="miembro-usuario-id"
            type="text"
            value={usuarioEvaluadorId}
            onChange={(e) => setUsuarioEvaluadorId(e.target.value)}
            placeholder="Identificador del usuario (UUID) del evaluador"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <fieldset>
          <legend className="mb-2 text-xs font-semibold text-[#0F172A]">
            Tipo de Evaluador <span className="text-[#EF4444]">*</span>
          </legend>
          <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
            {(
              [
                {
                  valor: "INTERNO" as const,
                  titulo: "Evaluador Interno",
                  desc: "Miembro perteneciente al equipo de la Fundación.",
                },
                {
                  valor: "EXTERNO" as const,
                  titulo: "Evaluador Externo",
                  desc: "Especialista académico o par invitado externo.",
                },
              ] as const
            ).map((opcion) => {
              const seleccionado = tipo === opcion.valor;
              return (
                <label
                  key={opcion.valor}
                  className={`cursor-pointer rounded-xl border p-3 transition-colors ${
                    seleccionado
                      ? "border-[#F97316] bg-[#FFF7ED]"
                      : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <input
                      type="radio"
                      name="tipo-evaluador"
                      value={opcion.valor}
                      checked={seleccionado}
                      onChange={() => setTipo(opcion.valor)}
                      className="accent-[#F97316]"
                    />
                    <span className="text-xs font-semibold text-[#0F172A]">{opcion.titulo}</span>
                  </div>
                  <p className="mt-1 pl-5 text-[11px] text-[#64748B]">{opcion.desc}</p>
                </label>
              );
            })}
          </div>
        </fieldset>
      </form>
    </Modal>
  );
}
