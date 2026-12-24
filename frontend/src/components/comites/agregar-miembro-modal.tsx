"use client";

import { useEffect, useState, type FormEvent } from "react";
import { UserPlus } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorUsuarioInterno } from "@/components/evaluacion/selector-usuario-interno";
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
  usuarioActualNombre?: string | null;
  onAdded: (comiteActualizado: ComiteEvaluadorDto) => void;
}

export function AgregarMiembroModal({
  open,
  onClose,
  comiteId,
  nombreComite,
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
      setErrorValidacion(
        tipo === "INTERNO"
          ? "Elige a la persona evaluadora de la lista o ingresa un identificador válido."
          : "Ingresa un identificador válido para el Evaluador Externo.",
      );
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

        {tipo === "INTERNO" ? (
          <SelectorUsuarioInterno
            id="miembro-usuario-interno"
            habilitado={open && tipo === "INTERNO"}
            valorSubjectId={usuarioEvaluadorId}
            onCambiar={(subjectId) => {
              setUsuarioEvaluadorId(subjectId);
              setErrorValidacion(null);
            }}
            etiqueta="Persona evaluadora interna"
            etiquetaManual="Identificador de la persona"
            obligatorio
            deshabilitado={guardando}
            mostrarAccionUsuarioActual
            usuarioActual={{
              subjectId: usuarioActualId,
              nombre: usuarioActualNombre,
            }}
          />
        ) : (
          <div>
            <label
              htmlFor="miembro-usuario-externo"
              className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
            >
              Identificador de la persona evaluadora externa{" "}
              <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="miembro-usuario-externo"
              type="text"
              disabled={guardando}
              value={usuarioEvaluadorId}
              onChange={(e) => {
                setUsuarioEvaluadorId(e.target.value);
                setErrorValidacion(null);
              }}
              placeholder="Ingresa el identificador asignado al Evaluador Externo"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] placeholder:font-sans placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
            <p className="mt-1 text-[11px] text-[#64748B]">
              Los evaluadores externos se vinculan mediante su identificador de cuenta asignada.
            </p>
          </div>
        )}
      </form>
    </Modal>
  );
}
