"use client";

import { useEffect, useState, type FormEvent } from "react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorConvocatoria } from "@/components/evaluacion/selector-convocatoria";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { crearRubrica } from "@/lib/api/ms-pos/rubricas.service";
import type {
  ConvocatoriaAuxiliarOption,
  ProgramaAuxiliarOption,
  RubricaDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface CrearRubricaModalProps {
  open: boolean;
  onClose: () => void;
  programas: readonly ProgramaAuxiliarOption[];
  convocatorias: readonly ConvocatoriaAuxiliarOption[];
  onCreated: (rubrica: RubricaDto) => void;
}

const MAX_NOMBRE = 200;

export function CrearRubricaModal({
  open,
  onClose,
  programas,
  convocatorias,
  onCreated,
}: CrearRubricaModalProps) {
  const [programaBecaId, setProgramaBecaId] = useState("");
  const [convocatoriaId, setConvocatoriaId] = useState("");
  const [nombre, setNombre] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!open) return;
    setErrorValidacion(null);
    setErrorApi(null);
  }, [open]);

  const esDuplicada = errorApi instanceof ApiProblemError && errorApi.codigo === "RUBRICA_DUPLICADA";

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const progTrim = programaBecaId.trim();
    const convTrim = convocatoriaId.trim();
    const nombreTrim = nombre.trim();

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
      setErrorValidacion("El nombre de la Rúbrica de Evaluación es obligatorio.");
      return;
    }
    if (nombreTrim.length > MAX_NOMBRE) {
      setErrorValidacion(`El nombre no puede superar los ${MAX_NOMBRE} caracteres.`);
      return;
    }

    setGuardando(true);
    try {
      const creada = await crearRubrica({
        programaBecaId: progTrim,
        convocatoriaId: convTrim,
        nombre: nombreTrim,
      });
      setProgramaBecaId("");
      setConvocatoriaId("");
      setNombre("");
      onCreated(creada);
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
      title="Crear Rúbrica de Evaluación"
      subtitle="Se creará en estado Borrador para configurar criterios y pesos porcentuales."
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
            form="form-crear-rubrica"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {guardando ? "Creando..." : "Crear en Borrador"}
          </button>
        </>
      }
    >
      <form id="form-crear-rubrica" onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

        {esDuplicada && (
          <p className="rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2.5 text-xs text-[#9A3412]">
            Ya existe una Rúbrica de Evaluación para esta combinación de Programa de Beca y
            Convocatoria. Cierra esta ventana y ábrela mediante el buscador{" "}
            <strong>Buscar rúbrica por nombre o referencia</strong>.
          </p>
        )}

        <SelectorPrograma
          id="crear-rubrica-programa"
          programas={programas}
          valorId={programaBecaId}
          obligatorio
          deshabilitado={guardando}
          onCambiar={(nuevoId) => {
            setProgramaBecaId(nuevoId);
            setErrorValidacion(null);
            if (programas.length > 0 && convocatoriaId) {
              const convActual = convocatorias.find((c) => c.id === convocatoriaId);
              if (convActual && nuevoId && convActual.programaBecaId !== nuevoId) {
                setConvocatoriaId("");
              }
            }
          }}
        />

        <SelectorConvocatoria
          id="crear-rubrica-convocatoria"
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
            <label htmlFor="crear-rubrica-nombre" className="text-xs font-semibold text-[#0F172A]">
              Nombre de la Rúbrica de Evaluación <span className="text-[#EF4444]">*</span>
            </label>
            <span className="text-[11px] text-[#64748B] tabular-nums">
              {nombre.trim().length}/{MAX_NOMBRE}
            </span>
          </div>
          <input
            id="crear-rubrica-nombre"
            type="text"
            maxLength={MAX_NOMBRE}
            value={nombre}
            onChange={(e) => setNombre(e.target.value)}
            placeholder="Ej. Rúbrica de Mérito Académico y Socioeconómico 2026-II"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>
      </form>
    </Modal>
  );
}
