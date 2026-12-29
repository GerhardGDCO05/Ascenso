"use client";

import { useEffect, useState, type FormEvent } from "react";
import { UserPlus } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPersonaComite } from "./selector-persona-comite";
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
  programaId: string;
  miembrosActivos: string[];
  usuarioActualId?: string;
  usuarioActualNombre?: string | null;
  onAdded: (comiteActualizado: ComiteEvaluadorDto) => void;
}

export function AgregarMiembroModal({
  open,
  onClose,
  comiteId,
  nombreComite,
  programaId,
  miembrosActivos,
  usuarioActualId,
  usuarioActualNombre,
  onAdded,
}: AgregarMiembroModalProps) {
  const [usuarioEvaluadorId, setUsuarioEvaluadorId] = useState("");
  const [tipo, setTipo] = useState<TipoEvaluador>("INTERNO");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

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
      setErrorValidacion("Elige a la persona evaluadora de la lista.");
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
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Agregar Miembro del Comité"
      subtitle={`Incorpora un Evaluador Interno o Evaluador Externo a "${nombreComite}".`}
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
                      disabled={guardando}
                      onChange={() => {
                        setTipo(opcion.valor);
                        setUsuarioEvaluadorId("");
                        setErrorValidacion(null);
                      }}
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

        <SelectorPersonaComite
          key={tipo}
          id="miembro-usuario"
          programaId={programaId}
          excluir={miembrosActivos}
          valor={usuarioEvaluadorId}
          onCambiar={(subject) => {
            setUsuarioEvaluadorId(subject);
            setErrorValidacion(null);
          }}
          etiqueta={tipo === "INTERNO" ? "Persona evaluadora interna" : "Persona evaluadora externa"}
          deshabilitado={guardando}
          usuarioActualId={usuarioActualId}
          usuarioActualNombre={usuarioActualNombre}
        />
      </form>
    </Modal>
  );
}
