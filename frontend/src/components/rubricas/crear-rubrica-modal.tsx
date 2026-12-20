"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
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
  const [modoManualPrograma, setModoManualPrograma] = useState(false);
  const [modoManualConvocatoria, setModoManualConvocatoria] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!open) return;
    setErrorValidacion(null);
    setErrorApi(null);
    setModoManualPrograma(programas.length === 0);
    setModoManualConvocatoria(convocatorias.length === 0);
  }, [open, programas.length, convocatorias.length]);

  const convocatoriasFiltradas = useMemo(() => {
    if (!programaBecaId.trim()) return convocatorias;
    return convocatorias.filter((c) => c.programaBecaId === programaBecaId.trim());
  }, [convocatorias, programaBecaId]);

  const esDuplicada = errorApi instanceof ApiProblemError && errorApi.codigo === "RUBRICA_DUPLICADA";

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const progTrim = programaBecaId.trim();
    const convTrim = convocatoriaId.trim();
    const nombreTrim = nombre.trim();

    if (!esGuidValido(progTrim)) {
      setErrorValidacion("Selecciona o ingresa un UUID válido para el Programa de Beca.");
      return;
    }
    if (!esGuidValido(convTrim)) {
      setErrorValidacion("Selecciona o ingresa un UUID válido para la Convocatoria.");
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
      eyebrow="RF-07 · HU 7.1"
      title="Crear Rúbrica de Evaluación"
      subtitle="Se creará en estado BORRADOR para configurar criterios y pesos porcentuales."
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
            Convocatoria. Cierra esta ventana y ábrela desde el buscador ingresando su UUID de
            rúbrica.
          </p>
        )}

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label htmlFor="crear-rubrica-programa" className="text-xs font-semibold text-[#0F172A]">
              Programa de Beca <span className="text-[#EF4444]">*</span>
            </label>
            {programas.length > 0 && (
              <button
                type="button"
                onClick={() => setModoManualPrograma((prev) => !prev)}
                className="text-[11px] font-medium text-[#EA580C] hover:underline"
              >
                {modoManualPrograma ? "Usar selector de catálogo" : "Ingresar UUID manual"}
              </button>
            )}
          </div>

          {!modoManualPrograma && programas.length > 0 ? (
            <select
              id="crear-rubrica-programa"
              value={programaBecaId}
              onChange={(e) => {
                setProgramaBecaId(e.target.value);
                if (!modoManualConvocatoria) setConvocatoriaId("");
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Selecciona un Programa de Beca...</option>
              {programas.map((programa) => (
                <option key={programa.id} value={programa.id}>
                  {programa.codigo} — {programa.nombre} ({programa.estado})
                </option>
              ))}
            </select>
          ) : (
            <input
              id="crear-rubrica-programa"
              type="text"
              value={programaBecaId}
              onChange={(e) => setProgramaBecaId(e.target.value)}
              placeholder="01966000-0000-7000-8000-000000000000"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label
              htmlFor="crear-rubrica-convocatoria"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Convocatoria <span className="text-[#EF4444]">*</span>
            </label>
            {convocatorias.length > 0 && (
              <button
                type="button"
                onClick={() => setModoManualConvocatoria((prev) => !prev)}
                className="text-[11px] font-medium text-[#EA580C] hover:underline"
              >
                {modoManualConvocatoria ? "Usar selector disponible" : "Ingresar UUID manual"}
              </button>
            )}
          </div>

          {!modoManualConvocatoria && convocatoriasFiltradas.length > 0 ? (
            <select
              id="crear-rubrica-convocatoria"
              value={convocatoriaId}
              onChange={(e) => {
                const elegidaId = e.target.value;
                setConvocatoriaId(elegidaId);
                const conv = convocatoriasFiltradas.find((c) => c.id === elegidaId);
                if (conv && !programaBecaId) {
                  setProgramaBecaId(conv.programaBecaId);
                }
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Selecciona una Convocatoria...</option>
              {convocatoriasFiltradas.map((conv) => (
                <option key={conv.id} value={conv.id}>
                  {conv.codigo} — {conv.nombre} ({conv.estado})
                </option>
              ))}
            </select>
          ) : (
            <input
              id="crear-rubrica-convocatoria"
              type="text"
              value={convocatoriaId}
              onChange={(e) => setConvocatoriaId(e.target.value)}
              placeholder="UUID de la Convocatoria (ej. 01966000-...)"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
          <p className="mt-1 text-[11px] text-[#64748B]">
            Si la convocatoria aún está en borrador o no aparece en el selector auxiliar, ingresa su
            UUID directamente.
          </p>
        </div>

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
