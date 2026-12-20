"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { UserCheck } from "lucide-react";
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
  initialProgramaBecaId,
  initialConvocatoriaId,
  onCreated,
}: CrearComiteModalProps) {
  const [programaBecaId, setProgramaBecaId] = useState("");
  const [convocatoriaId, setConvocatoriaId] = useState("");
  const [nombre, setNombre] = useState("");
  const [jefaturaUsuarioId, setJefaturaUsuarioId] = useState("");
  const [modoManualPrograma, setModoManualPrograma] = useState(false);
  const [modoManualConvocatoria, setModoManualConvocatoria] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const estabaAbiertoRef = useRef(false);
  const usuarioActualValido = Boolean(usuarioActualId && esGuidValido(usuarioActualId));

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
    setModoManualPrograma(
      programas.length === 0 || (Boolean(progInicial) && !programas.some((p) => p.id === progInicial)),
    );
    setModoManualConvocatoria(
      convocatorias.length === 0 ||
        (Boolean(convInicial) && !convocatorias.some((c) => c.id === convInicial)),
    );
  }, [open, programas, convocatorias, initialProgramaBecaId, initialConvocatoriaId]);

  const convocatoriasFiltradas = useMemo(() => {
    if (!programaBecaId.trim()) return convocatorias;
    return convocatorias.filter((c) => c.programaBecaId === programaBecaId.trim());
  }, [convocatorias, programaBecaId]);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const progTrim = programaBecaId.trim();
    const convTrim = convocatoriaId.trim();
    const nombreTrim = nombre.trim();
    const jefaturaTrim = jefaturaUsuarioId.trim();

    if (!esGuidValido(progTrim)) {
      setErrorValidacion("Selecciona o ingresa un UUID válido para el Programa de Beca.");
      return;
    }
    if (!esGuidValido(convTrim)) {
      setErrorValidacion("Selecciona o ingresa un UUID válido para la Convocatoria.");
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
      setErrorValidacion("Ingresa un UUID válido para el usuario de Jefatura del comité.");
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
      eyebrow="RF-06 · HU 6.1"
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

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label htmlFor="crear-comite-programa" className="text-xs font-semibold text-[#0F172A]">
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
              id="crear-comite-programa"
              value={programaBecaId}
              onChange={(e) => {
                setProgramaBecaId(e.target.value);
                if (!modoManualConvocatoria) setConvocatoriaId("");
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Selecciona un Programa de Beca...</option>
              {programas.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.codigo} — {p.nombre}
                </option>
              ))}
            </select>
          ) : (
            <input
              id="crear-comite-programa"
              type="text"
              value={programaBecaId}
              onChange={(e) => setProgramaBecaId(e.target.value)}
              placeholder="UUID del Programa de Beca"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label
              htmlFor="crear-comite-convocatoria"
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
              id="crear-comite-convocatoria"
              value={convocatoriaId}
              onChange={(e) => {
                const elegidaId = e.target.value;
                setConvocatoriaId(elegidaId);
                const conv = convocatoriasFiltradas.find((c) => c.id === elegidaId);
                if (conv && !programaBecaId) setProgramaBecaId(conv.programaBecaId);
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Selecciona una Convocatoria...</option>
              {convocatoriasFiltradas.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.codigo} — {c.nombre} ({c.estado})
                </option>
              ))}
            </select>
          ) : (
            <input
              id="crear-comite-convocatoria"
              type="text"
              value={convocatoriaId}
              onChange={(e) => setConvocatoriaId(e.target.value)}
              placeholder="UUID de la Convocatoria"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          )}
        </div>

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
            value={nombre}
            onChange={(e) => setNombre(e.target.value)}
            placeholder="Ej. Comité Evaluador Ingeniería y Ciencias 2026-II"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2">
            <label
              htmlFor="crear-comite-jefatura"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Usuario de Jefatura (UUID) <span className="text-[#EF4444]">*</span>
            </label>
            {usuarioActualValido && usuarioActualId && (
              <button
                type="button"
                onClick={() => setJefaturaUsuarioId(usuarioActualId)}
                className="inline-flex items-center gap-1 text-[11px] font-medium text-[#EA580C] hover:underline"
              >
                <UserCheck className="h-3 w-3" />
                Usar mi usuario actual
              </button>
            )}
          </div>
          <input
            id="crear-comite-jefatura"
            type="text"
            value={jefaturaUsuarioId}
            onChange={(e) => setJefaturaUsuarioId(e.target.value)}
            placeholder="Identificador del usuario (UUID) responsable de Jefatura"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            La Jefatura queda incorporada automáticamente como miembro activo del comité y no puede
            desvincularse directamente.
          </p>
        </div>
      </form>
    </Modal>
  );
}
