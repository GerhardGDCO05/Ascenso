"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Copy } from "lucide-react";
import {
  etiquetaEstadoRubrica,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { SelectorConvocatoria } from "@/components/evaluacion/selector-convocatoria";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { clonarRubrica } from "@/lib/api/ms-pos/rubricas.service";
import type {
  ConvocatoriaAuxiliarOption,
  ProgramaAuxiliarOption,
  RubricaDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export interface ClonarRubricaModalProps {
  open: boolean;
  onClose: () => void;
  rubricaOrigen: RubricaDto;
  programas: readonly ProgramaAuxiliarOption[];
  convocatorias: readonly ConvocatoriaAuxiliarOption[];
  onCloned: (rubricaClonada: RubricaDto) => void;
}

const MAX_NOMBRE = 200;

export function ClonarRubricaModal({
  open,
  onClose,
  rubricaOrigen,
  programas,
  convocatorias,
  onCloned,
}: ClonarRubricaModalProps) {
  const [programaDestinoId, setProgramaDestinoId] = useState("");
  const [convocatoriaDestinoId, setConvocatoriaDestinoId] = useState("");
  const [nombrePersonalizado, setNombrePersonalizado] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [clonando, setClonando] = useState(false);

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
    setProgramaDestinoId("");
    setConvocatoriaDestinoId("");
    setNombrePersonalizado("");
  }, [open]);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const convTrim = convocatoriaDestinoId.trim();
    const progTrim = programaDestinoId.trim();
    const nombreTrim = nombrePersonalizado.trim();

    if (!esGuidValido(convTrim)) {
      setErrorValidacion(
        convocatorias.length > 0
          ? "Selecciona una Convocatoria destino de la lista."
          : "Ingresa una referencia válida para la Convocatoria destino.",
      );
      return;
    }
    if (progTrim && !esGuidValido(progTrim)) {
      setErrorValidacion(
        programas.length > 0
          ? "Selecciona un Programa de Beca destino válido o deja el campo vacío."
          : "Ingresa una referencia válida para el Programa de Beca destino o deja el campo vacío.",
      );
      return;
    }
    if (nombreTrim.length > MAX_NOMBRE) {
      setErrorValidacion(`El nombre personalizado no puede superar los ${MAX_NOMBRE} caracteres.`);
      return;
    }

    setClonando(true);
    try {
      const clonada = await clonarRubrica(rubricaOrigen.id, {
        convocatoriaDestinoId: convTrim,
        programaBecaDestinoId: progTrim || null,
        nombre: nombreTrim || null,
      });
      onCloned(clonada);
      onClose();
    } catch (err) {
      setErrorApi(err);
    } finally {
      setClonando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Clonar Rúbrica de Evaluación"
      subtitle="Genera una nueva rúbrica independiente en estado Borrador copiando todos los criterios y pesos."
      maxWidthClass="max-w-xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={clonando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-clonar-rubrica"
            disabled={clonando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Copy className="h-4 w-4" />
            {clonando ? "Clonando..." : "Clonar Rúbrica"}
          </button>
        </>
      }
    >
      <form id="form-clonar-rubrica" onSubmit={manejarEnvio} className="space-y-4">
        <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
          <span className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
            Rúbrica origen
          </span>
          <p className="mt-0.5 text-sm font-semibold text-[#0F172A]">{rubricaOrigen.nombre}</p>
          <p className="mt-1 text-[#475569]">
            Estado: <strong>{etiquetaEstadoRubrica(rubricaOrigen.estado)}</strong> ·{" "}
            {rubricaOrigen.criterios.length} criterios · Suma{" "}
            {rubricaOrigen.sumaPesos.toFixed(2)}%
          </p>
        </div>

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
          id="clonar-programa"
          programas={programas}
          valorId={programaDestinoId}
          etiqueta="Programa de Beca destino"
          textoOpcional="opcional"
          placeholder="Dejar vacío para conservar el Programa de Beca origen"
          deshabilitado={clonando}
          onCambiar={(nuevoId) => {
            setProgramaDestinoId(nuevoId);
            setErrorValidacion(null);
            if (programas.length > 0 && convocatoriaDestinoId && nuevoId) {
              const convActual = convocatorias.find((c) => c.id === convocatoriaDestinoId);
              if (convActual && convActual.programaBecaId !== nuevoId) {
                setConvocatoriaDestinoId("");
              }
            }
          }}
        />

        <SelectorConvocatoria
          id="clonar-convocatoria"
          convocatorias={convocatorias}
          programaBecaId={programaDestinoId}
          excluirConvocatoriaIds={[rubricaOrigen.convocatoriaId]}
          valorId={convocatoriaDestinoId}
          etiqueta="Convocatoria destino"
          obligatorio
          placeholder="Buscar Convocatoria destino por nombre o código..."
          deshabilitado={clonando}
          onCambiar={(nuevoId) => {
            setConvocatoriaDestinoId(nuevoId);
            setErrorValidacion(null);
          }}
        />

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label htmlFor="clonar-nombre" className="text-xs font-semibold text-[#0F172A]">
              Nombre personalizado <span className="font-normal text-[#64748B]">(opcional)</span>
            </label>
            <span className="text-[11px] text-[#64748B] tabular-nums">
              {nombrePersonalizado.trim().length}/{MAX_NOMBRE}
            </span>
          </div>
          <input
            id="clonar-nombre"
            type="text"
            maxLength={MAX_NOMBRE}
            value={nombrePersonalizado}
            onChange={(e) => setNombrePersonalizado(e.target.value)}
            placeholder="Dejar vacío para heredar el nombre base automáticamente"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>
      </form>
    </Modal>
  );
}
