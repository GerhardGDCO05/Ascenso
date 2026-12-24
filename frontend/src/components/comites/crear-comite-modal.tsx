"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorConvocatoria } from "@/components/evaluacion/selector-convocatoria";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import { SelectorUsuarioInterno } from "@/components/evaluacion/selector-usuario-interno";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { crearComiteEvaluador } from "@/lib/api/ms-pos/comites.service";
import type {
  ComiteEvaluadorDto,
  ConvocatoriaAuxiliarOption,
  ProgramaAuxiliarOption,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export interface CrearComiteModalProps {
  open: boolean;
  onClose: () => void;
  programas: readonly ProgramaAuxiliarOption[];
  convocatorias: readonly ConvocatoriaAuxiliarOption[];
  usuarioActualId?: string;
  usuarioActualNombre?: string | null;
  initialProgramaBecaId?: string;
  initialConvocatoriaId?: string;
  onCreated: (comite: ComiteEvaluadorDto) => void;
}

const MAX_NOMBRE = 200;

export function CrearComiteModal({
  open,
  onClose,
  programas,
  convocatorias,
  usuarioActualId,
  usuarioActualNombre,
  initialProgramaBecaId,
  initialConvocatoriaId,
  onCreated,
}: CrearComiteModalProps) {
  const [programaBecaId, setProgramaBecaId] = useState("");
  const [convocatoriaId, setConvocatoriaId] = useState("");
  const [nombre, setNombre] = useState("");
  const [jefaturaUsuarioId, setJefaturaUsuarioId] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const estabaAbiertoRef = useRef(false);

  useEffect(() => {
    if (!open) {
      estabaAbiertoRef.current = false;
      return;
    }
    if (estabaAbiertoRef.current) return;
    estabaAbiertoRef.current = true;

    setErrorValidacion(null);
    setErrorApi(null);

    const progInicial = initialProgramaBecaId?.trim() ?? "";
    const convInicial = initialConvocatoriaId?.trim() ?? "";
    setProgramaBecaId(progInicial);
    setConvocatoriaId(convInicial);
  }, [open, initialProgramaBecaId, initialConvocatoriaId]);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const progTrim = programaBecaId.trim();
    const convTrim = convocatoriaId.trim();
    const nombreTrim = nombre.trim();
    const jefaturaTrim = jefaturaUsuarioId.trim();

    if (!esGuidValido(progTrim)) {
      setErrorValidacion(
        programas.length > 0
          ? "Selecciona un Programa de Beca de la lista."
          : "Ingresa una referencia válida para el Programa de Beca.",
      );
      return;
    }
    if (!esGuidValido(convTrim)) {
      setErrorValidacion(
        convocatorias.length > 0
          ? "Selecciona una Convocatoria de la lista."
          : "Ingresa una referencia válida para la Convocatoria.",
      );
      return;
    }
    if (!nombreTrim) {
      setErrorValidacion("El nombre del Comité Evaluador es obligatorio.");
      return;
    }
    if (nombreTrim.length > MAX_NOMBRE) {
      setErrorValidacion(`El nombre no puede superar los ${MAX_NOMBRE} caracteres.`);
      return;
    }
    if (!esGuidValido(jefaturaTrim)) {
      setErrorValidacion(
        "Elige a la persona responsable de Jefatura de la lista o ingresa un identificador válido.",
      );
      return;
    }

    setGuardando(true);
    try {
      const creado = await crearComiteEvaluador({
        programaBecaId: progTrim,
        convocatoriaId: convTrim,
        nombre: nombreTrim,
        jefaturaUsuarioId: jefaturaTrim,
      });
      setNombre("");
      setJefaturaUsuarioId("");
      onCreated(creado);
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
      title="Conformar Comité Evaluador"
      subtitle="Designa la Jefatura inicial del comité para un Programa de Beca y una Convocatoria."
      maxWidthClass="max-w-xl"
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
            form="form-crear-comite"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {guardando ? "Conformando..." : "Conformar Comité"}
          </button>
        </>
      }
    >
      <form id="form-crear-comite" onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

        <SelectorPrograma
          id="crear-comite-programa"
          programas={programas}
          valorId={programaBecaId}
          obligatorio
          deshabilitado={guardando}
          onCambiar={(nuevoId) => {
            setProgramaBecaId(nuevoId);
            setErrorValidacion(null);
            if (nuevoId !== programaBecaId) {
              setConvocatoriaId("");
            }
          }}
        />

        <SelectorConvocatoria
          id="crear-comite-convocatoria"
          convocatorias={convocatorias}
          programaBecaId={programaBecaId}
          valorId={convocatoriaId}
          obligatorio
          deshabilitado={guardando}
          onCambiar={(nuevoId, conv) => {
            setConvocatoriaId(nuevoId);
            setErrorValidacion(null);
            if (conv && !programaBecaId) {
              setProgramaBecaId(conv.programaBecaId);
            }
          }}
        />

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label htmlFor="crear-comite-nombre" className="text-xs font-semibold text-[#0F172A]">
              Nombre del Comité Evaluador <span className="text-[#EF4444]">*</span>
            </label>
            <span className="text-[11px] text-[#64748B] tabular-nums">
              {nombre.trim().length}/{MAX_NOMBRE}
            </span>
          </div>
          <input
            id="crear-comite-nombre"
            type="text"
            maxLength={MAX_NOMBRE}
            disabled={guardando}
            value={nombre}
            onChange={(e) => {
              setNombre(e.target.value);
              setErrorValidacion(null);
            }}
            placeholder="Ej. Comité Evaluador Ingeniería y Ciencias 2026-II"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
          />
        </div>

        <div>
          <SelectorUsuarioInterno
            id="crear-comite-jefatura"
            habilitado={open}
            valorSubjectId={jefaturaUsuarioId}
            onCambiar={(subjectId) => {
              setJefaturaUsuarioId(subjectId);
              setErrorValidacion(null);
            }}
            etiqueta="Persona responsable de Jefatura"
            etiquetaManual="Identificador de la persona de Jefatura"
            obligatorio
            deshabilitado={guardando}
            mostrarAccionUsuarioActual
            usuarioActual={{
              subjectId: usuarioActualId,
              nombre: usuarioActualNombre,
            }}
          />
          <p className="mt-1.5 text-[11px] text-[#64748B]">
            La Jefatura queda incorporada automáticamente como miembro activo del comité y no puede
            desvincularse directamente.
          </p>
        </div>
      </form>
    </Modal>
  );
}
