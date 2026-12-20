"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Copy } from "lucide-react";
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
  const [modoManualPrograma, setModoManualPrograma] = useState(false);
  const [modoManualConvocatoria, setModoManualConvocatoria] = useState(false);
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
    setModoManualPrograma(programas.length === 0);
    setModoManualConvocatoria(convocatorias.length === 0);
  }, [open, programas.length, convocatorias.length]);

  const programaFiltroEfectivo = programaDestinoId.trim() || rubricaOrigen.programaBecaId;

  const convocatoriasFiltradas = useMemo(() => {
    const filtradas = convocatorias.filter((c) => c.id !== rubricaOrigen.convocatoriaId);
    if (!programaDestinoId.trim()) {
      return filtradas;
    }
    return filtradas.filter((c) => c.programaBecaId === programaFiltroEfectivo);
  }, [convocatorias, programaDestinoId, programaFiltroEfectivo, rubricaOrigen.convocatoriaId]);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const convTrim = convocatoriaDestinoId.trim();
    const progTrim = programaDestinoId.trim();
    const nombreTrim = nombrePersonalizado.trim();

    if (!esGuidValido(convTrim)) {
      setErrorValidacion("Selecciona o ingresa un UUID válido para la Convocatoria destino.");
      return;
    }
    if (progTrim && !esGuidValido(progTrim)) {
      setErrorValidacion("El Programa de Beca destino debe ser un UUID válido o quedar vacío.");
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
      eyebrow="RF-07 · HU 7.3"
      title="Clonar Rúbrica de Evaluación"
      subtitle="Genera una nueva rúbrica independiente en estado BORRADOR copiando todos los criterios y pesos."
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
            Estado:{" "}
            <strong>
              {rubricaOrigen.estado === "PUBLICADA"
                ? "Publicada"
                : rubricaOrigen.estado === "BLOQUEADA"
                  ? "Bloqueada"
                  : "Borrador"}
            </strong>{" "}
            · {rubricaOrigen.criterios.length} criterios · Suma{" "}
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

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label htmlFor="clonar-programa" className="text-xs font-semibold text-[#0F172A]">
              Programa de Beca destino <span className="font-normal text-[#64748B]">(opcional)</span>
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
              id="clonar-programa"
              value={programaDestinoId}
              onChange={(e) => setProgramaDestinoId(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Mantener el mismo Programa de Beca de la rúbrica origen</option>
              {programas.map((programa) => (
                <option key={programa.id} value={programa.id}>
                  {programa.codigo} — {programa.nombre}
                </option>
              ))}
            </select>
          ) : (
            <input
              id="clonar-programa"
              type="text"
              value={programaDestinoId}
              onChange={(e) => setProgramaDestinoId(e.target.value)}
              placeholder="Dejar vacío para conservar el Programa de Beca origen"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label htmlFor="clonar-convocatoria" className="text-xs font-semibold text-[#0F172A]">
              Convocatoria destino <span className="text-[#EF4444]">*</span>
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
              id="clonar-convocatoria"
              value={convocatoriaDestinoId}
              onChange={(e) => setConvocatoriaDestinoId(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Selecciona una Convocatoria destino...</option>
              {convocatoriasFiltradas.map((conv) => (
                <option key={conv.id} value={conv.id}>
                  {conv.codigo} — {conv.nombre} ({conv.estado})
                </option>
              ))}
            </select>
          ) : (
            <input
              id="clonar-convocatoria"
              type="text"
              value={convocatoriaDestinoId}
              onChange={(e) => setConvocatoriaDestinoId(e.target.value)}
              placeholder="UUID de la Convocatoria destino"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
        </div>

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
