"use client";

import { useEffect, useState } from "react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import type { CarreraElegibleDto } from "@/lib/api/ms-prg/types";
import { agregarCarreraElegible } from "@/lib/api/ms-prg/universidades.service";

export interface AgregarCarreraModalProps {
  open: boolean;
  onClose: () => void;
  universidadId: string;
  universidadNombre: string;
  onSuccess: (carrera: CarreraElegibleDto) => void;
}

export function AgregarCarreraModal({
  open,
  onClose,
  universidadId,
  universidadNombre,
  onSuccess,
}: AgregarCarreraModalProps) {
  const [codigoCarrera, setCodigoCarrera] = useState("");
  const [nombre, setNombre] = useState("");
  const [duracionSemestres, setDuracionSemestres] = useState("8");
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setCodigoCarrera("");
    setNombre("");
    setDuracionSemestres("8");
  }, [open, universidadId]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);

    const duracion = Number.parseInt(duracionSemestres, 10);
    if (!Number.isFinite(duracion) || duracion <= 0) {
      setError(new Error("La duración en semestres debe ser mayor a 0."));
      return;
    }

    setGuardando(true);
    try {
      const creada = await agregarCarreraElegible(universidadId, {
        codigoCarrera: codigoCarrera.trim().toUpperCase(),
        nombre: nombre.trim(),
        duracionSemestres: duracion,
      });
      onSuccess(creada);
      onClose();
    } catch (err) {
      setError(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="Catálogo académico"
      title="Agregar Carrera Elegible"
      subtitle={universidadNombre}
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-agregar-carrera"
            disabled={guardando}
            className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
          >
            {guardando ? "Guardando..." : "Agregar carrera"}
          </button>
        </>
      }
    >
      <form id="form-agregar-carrera" onSubmit={manejarSubmit} className="space-y-4">
        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Código *</label>
            <input
              type="text"
              required
              value={codigoCarrera}
              onChange={(e) => setCodigoCarrera(e.target.value)}
              placeholder="ING-INF"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 font-mono text-sm uppercase focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div className="sm:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Duración (semestres) *
            </label>
            <input
              type="number"
              min="1"
              step="1"
              required
              value={duracionSemestres}
              onChange={(e) => setDuracionSemestres(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Nombre de la Carrera *
          </label>
          <input
            type="text"
            required
            value={nombre}
            onChange={(e) => setNombre(e.target.value)}
            placeholder="Ingeniería Informática"
            className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm focus:border-[#F97316] focus:outline-none"
          />
        </div>
      </form>
    </Modal>
  );
}
