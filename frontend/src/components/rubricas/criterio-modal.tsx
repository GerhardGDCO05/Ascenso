"use client";

import { useEffect, useState, type FormEvent } from "react";
import { RefreshCw } from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  agregarCriterioRubrica,
  editarCriterioRubrica,
} from "@/lib/api/ms-pos/rubricas.service";
import type { CriterioEvaluacionDto, RubricaDto } from "@/lib/api/ms-pos/types";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface CriterioModalProps {
  open: boolean;
  onClose: () => void;
  rubricaId: string;
  sumaPesosActual: number;
  criterioEditar: CriterioEvaluacionDto | null;
  onSaved: (rubricaActualizada: RubricaDto) => void;
  onReloadRubrica: () => void;
}

const MAX_NOMBRE = 200;
const MAX_DESCRIPCION = 1000;

function tieneMaximoDosDecimales(valor: number): boolean {
  return Math.round(valor * 100) / 100 === valor;
}

export function CriterioModal({
  open,
  onClose,
  rubricaId,
  sumaPesosActual,
  criterioEditar,
  onSaved,
  onReloadRubrica,
}: CriterioModalProps) {
  const [nombre, setNombre] = useState("");
  const [descripcion, setDescripcion] = useState("");
  const [pesoPorcentual, setPesoPorcentual] = useState("");
  const [puntajeMinimo, setPuntajeMinimo] = useState("0");
  const [puntajeMaximo, setPuntajeMaximo] = useState("100");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const esEdicion = criterioEditar !== null;

  useEffect(() => {
    if (!open) return;
    setErrorValidacion(null);
    setErrorApi(null);

    if (criterioEditar) {
      setNombre(criterioEditar.nombre);
      setDescripcion(criterioEditar.descripcion);
      setPesoPorcentual(String(criterioEditar.pesoPorcentual));
      setPuntajeMinimo(String(criterioEditar.puntajeMinimo));
      setPuntajeMaximo(String(criterioEditar.puntajeMaximo));
    } else {
      const sugerido = Math.max(0, Number((100 - sumaPesosActual).toFixed(2)));
      setNombre("");
      setDescripcion("");
      setPesoPorcentual(sugerido > 0 && sugerido <= 100 ? String(sugerido) : "");
      setPuntajeMinimo("0");
      setPuntajeMaximo("100");
    }
  }, [open, criterioEditar, sumaPesosActual]);

  const pesoNumero = Number(pesoPorcentual);
  const sumaProyectada = Number.isFinite(pesoNumero)
    ? Number(
        (
          sumaPesosActual -
          (criterioEditar ? criterioEditar.pesoPorcentual : 0) +
          pesoNumero
        ).toFixed(2),
      )
    : sumaPesosActual;

  const esRubricaBloqueada =
    errorApi instanceof ApiProblemError && errorApi.codigo === "RUBRICA_BLOQUEADA";

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const nombreTrim = nombre.trim();
    const descripcionTrim = descripcion.trim();
    const peso = Number(pesoPorcentual);
    const min = Number(puntajeMinimo);
    const max = Number(puntajeMaximo);

    if (!nombreTrim) {
      setErrorValidacion("El nombre del Criterio de Evaluación es obligatorio.");
      return;
    }
    if (nombreTrim.length > MAX_NOMBRE) {
      setErrorValidacion(`El nombre no puede superar los ${MAX_NOMBRE} caracteres.`);
      return;
    }
    if (!descripcionTrim) {
      setErrorValidacion("La descripción del Criterio de Evaluación es obligatoria.");
      return;
    }
    if (descripcionTrim.length > MAX_DESCRIPCION) {
      setErrorValidacion(`La descripción no puede superar los ${MAX_DESCRIPCION} caracteres.`);
      return;
    }
    if (!Number.isFinite(peso) || peso <= 0 || peso > 100) {
      setErrorValidacion("El Peso (%) debe ser mayor que 0 y menor o igual a 100.00.");
      return;
    }
    if (!tieneMaximoDosDecimales(peso)) {
      setErrorValidacion("El Peso (%) admite como máximo 2 decimales.");
      return;
    }
    if (!Number.isFinite(min) || min < 0 || min > 1000 || !tieneMaximoDosDecimales(min)) {
      setErrorValidacion("El puntaje mínimo debe estar entre 0.00 y 1000.00 (máx. 2 decimales).");
      return;
    }
    if (!Number.isFinite(max) || max < 0 || max > 1000 || !tieneMaximoDosDecimales(max)) {
      setErrorValidacion("El puntaje máximo debe estar entre 0.00 y 1000.00 (máx. 2 decimales).");
      return;
    }
    if (min >= max) {
      setErrorValidacion("El puntaje mínimo debe ser estrictamente menor que el puntaje máximo.");
      return;
    }

    const payload = {
      nombre: nombreTrim,
      descripcion: descripcionTrim,
      pesoPorcentual: peso,
      puntajeMinimo: min,
      puntajeMaximo: max,
    };

    setGuardando(true);
    try {
      const actualizada = criterioEditar
        ? await editarCriterioRubrica(rubricaId, criterioEditar.id, payload)
        : await agregarCriterioRubrica(rubricaId, payload);
      onSaved(actualizada);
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
      title={esEdicion ? "Editar Criterio de Evaluación" : "Agregar Criterio de Evaluación"}
      subtitle="Define la ponderación porcentual y el rango numérico que utilizarán los evaluadores."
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
            form="form-criterio-rubrica"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {guardando
              ? "Guardando..."
              : esEdicion
                ? "Guardar Cambios"
                : "Agregar Criterio"}
          </button>
        </>
      }
    >
      <form id="form-criterio-rubrica" onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

        {esRubricaBloqueada && (
          <div className="flex items-center justify-between gap-3 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2.5 text-xs text-[#9A3412]">
            <span>La rúbrica pasó a estado Bloqueada en el servidor.</span>
            <button
              type="button"
              onClick={() => {
                onReloadRubrica();
                onClose();
              }}
              className="inline-flex shrink-0 items-center gap-1 rounded-md border border-[#FDBA74] bg-white px-2.5 py-1 text-xs font-semibold text-[#EA580C] hover:bg-[#FFF7ED]"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Recargar rúbrica
            </button>
          </div>
        )}

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label htmlFor="criterio-nombre" className="text-xs font-semibold text-[#0F172A]">
              Nombre del criterio <span className="text-[#EF4444]">*</span>
            </label>
            <span className="text-[11px] text-[#64748B] tabular-nums">
              {nombre.trim().length}/{MAX_NOMBRE}
            </span>
          </div>
          <input
            id="criterio-nombre"
            type="text"
            maxLength={MAX_NOMBRE}
            value={nombre}
            onChange={(e) => setNombre(e.target.value)}
            placeholder="Ej. Trayectoria Académica"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label htmlFor="criterio-descripcion" className="text-xs font-semibold text-[#0F172A]">
              Descripción y guía de calificación <span className="text-[#EF4444]">*</span>
            </label>
            <span className="text-[11px] text-[#64748B] tabular-nums">
              {descripcion.trim().length}/{MAX_DESCRIPCION}
            </span>
          </div>
          <textarea
            id="criterio-descripcion"
            rows={3}
            maxLength={MAX_DESCRIPCION}
            value={descripcion}
            onChange={(e) => setDescripcion(e.target.value)}
            placeholder="Describe qué evidencias evalúa este criterio y cómo asignar el puntaje."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <div>
            <label htmlFor="criterio-peso" className="mb-1.5 block text-xs font-semibold text-[#0F172A]">
              Peso (%) <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="criterio-peso"
              type="number"
              step="0.01"
              min="0.01"
              max="100"
              value={pesoPorcentual}
              onChange={(e) => setPesoPorcentual(e.target.value)}
              placeholder="25.00"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="criterio-min" className="mb-1.5 block text-xs font-semibold text-[#0F172A]">
              Puntaje mínimo <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="criterio-min"
              type="number"
              step="0.01"
              min="0"
              max="1000"
              value={puntajeMinimo}
              onChange={(e) => setPuntajeMinimo(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="criterio-max" className="mb-1.5 block text-xs font-semibold text-[#0F172A]">
              Puntaje máximo <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="criterio-max"
              type="number"
              step="0.01"
              min="0.01"
              max="1000"
              value={puntajeMaximo}
              onChange={(e) => setPuntajeMaximo(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div className="flex items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs">
          <span className="text-[#475569]">Suma proyectada de pesos de la rúbrica:</span>
          <span
            className={`font-semibold tabular-nums ${
              sumaProyectada === 100
                ? "text-[#10B981]"
                : sumaProyectada > 100
                  ? "text-[#EF4444]"
                  : "text-[#D97706]"
            }`}
          >
            {sumaProyectada.toFixed(2)}% / 100.00%
          </span>
        </div>
      </form>
    </Modal>
  );
}
