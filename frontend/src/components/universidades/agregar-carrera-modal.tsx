"use client";

import { useEffect, useMemo, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, X } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ApiProblemError } from "@/lib/api/problem-details";
import type { CarreraElegibleDto } from "@/lib/api/ms-prg/types";
import { agregarCarreraElegible } from "@/lib/api/ms-prg/universidades.service";
import {
  validarCodigoCarrera,
  validarDuracionSemestres,
  validarNombreCarrera,
} from "@/lib/validation/universidades-form";

export interface AgregarCarreraModalProps {
  open: boolean;
  onClose: () => void;
  universidadId: string;
  universidadNombre: string;
  onSuccess: (carrera: CarreraElegibleDto) => void;
}

type CampoCarrera = "codigoCarrera" | "duracionSemestres" | "nombre";

const TODOS_CAMPOS: Record<CampoCarrera, boolean> = {
  codigoCarrera: true,
  duracionSemestres: true,
  nombre: true,
};

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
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
  const [tocados, setTocados] = useState<Partial<Record<CampoCarrera, boolean>>>({});
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setTocados({});
    setCodigoCarrera("");
    setNombre("");
    setDuracionSemestres("8");
  }, [open, universidadId]);

  const erroresCampos = useMemo<Record<CampoCarrera, string | null>>(
    () => ({
      codigoCarrera: validarCodigoCarrera(codigoCarrera),
      duracionSemestres: validarDuracionSemestres(duracionSemestres),
      nombre: validarNombreCarrera(nombre),
    }),
    [codigoCarrera, duracionSemestres, nombre],
  );

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoCarrera) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
  }

  function errorVisible(campo: CampoCarrera): string | null {
    if (
      campo === "codigoCarrera" &&
      error instanceof ApiProblemError &&
      error.codigo === "CODIGO_CARRERA_DUPLICADO"
    ) {
      return `${universidadNombre} ya tiene registrada una carrera con el código '${codigoCarrera.trim().toUpperCase()}'.`;
    }
    return tocados[campo] ? erroresCampos[campo] : null;
  }

  const mensajeErrorServidor = useMemo(() => {
    if (!error) return null;
    if (error instanceof ApiProblemError) {
      if (error.codigo === "CODIGO_CARRERA_DUPLICADO") {
        return `${universidadNombre} ya tiene registrada una carrera con el código '${codigoCarrera.trim().toUpperCase()}'.`;
      }
      const detalle = error.detail ?? error.message;
      return detalle
        .replace(
          /'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}'/gi,
          `'${universidadNombre}'`,
        )
        .replace(/\s*\(RN-[A-Z]{2,5}-\d{1,3}\)/gi, "");
    }
    return error instanceof Error ? error.message : "No se pudo completar la operación.";
  }, [error, universidadNombre, codigoCarrera]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setTocados(TODOS_CAMPOS);

    if (!formularioValido) {
      return;
    }

    const duracion = Number.parseInt(duracionSemestres, 10);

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
        <div className="flex w-full flex-wrap items-center justify-end gap-3">
          {mensajeErrorServidor && (
            <div
              role="alert"
              className="mr-auto flex min-w-0 flex-1 items-center gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 text-[#DC2626]" />
              <span className="min-w-0 flex-1 leading-snug">
                {textoVisible(mensajeErrorServidor, "No se pudo completar la operación.")}
              </span>
              <button
                type="button"
                onClick={() => setError(null)}
                className="shrink-0 rounded p-0.5 text-[#991B1B]/70 hover:text-[#991B1B]"
                aria-label="Ocultar error"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          <div className="flex shrink-0 items-center gap-2.5">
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
          </div>
        </div>
      }
    >
      <form id="form-agregar-carrera" onSubmit={manejarSubmit} noValidate className="space-y-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Código *</label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("codigoCarrera"))}
              value={codigoCarrera}
              onChange={(e) => {
                setCodigoCarrera(e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase());
                marcarTocado("codigoCarrera");
                if (
                  error instanceof ApiProblemError &&
                  error.codigo === "CODIGO_CARRERA_DUPLICADO"
                ) {
                  setError(null);
                }
              }}
              onBlur={() => marcarTocado("codigoCarrera")}
              placeholder="ING-INF"
              className={claseInput(
                Boolean(errorVisible("codigoCarrera")),
                "h-10 w-full rounded-lg border px-3 font-mono text-sm uppercase focus:outline-none",
              )}
            />
            {errorVisible("codigoCarrera") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("codigoCarrera")}
              </p>
            )}
          </div>
          <div className="sm:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Duración (semestres) *
            </label>
            <input
              type="text"
              inputMode="numeric"
              required
              aria-invalid={Boolean(errorVisible("duracionSemestres"))}
              value={duracionSemestres}
              onChange={(e) => {
                setDuracionSemestres(e.target.value.replace(/\D/g, "").slice(0, 2));
                marcarTocado("duracionSemestres");
              }}
              onBlur={() => marcarTocado("duracionSemestres")}
              placeholder="8"
              className={claseInput(
                Boolean(errorVisible("duracionSemestres")),
                "h-10 w-full rounded-lg border px-3 text-sm tabular-nums focus:outline-none",
              )}
            />
            {errorVisible("duracionSemestres") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("duracionSemestres")}
              </p>
            )}
          </div>
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Nombre de la Carrera *
          </label>
          <input
            type="text"
            required
            aria-invalid={Boolean(errorVisible("nombre"))}
            value={nombre}
            onChange={(e) => {
              setNombre(e.target.value);
              marcarTocado("nombre");
            }}
            onBlur={() => marcarTocado("nombre")}
            placeholder="Ingeniería Informática"
            className={claseInput(
              Boolean(errorVisible("nombre")),
              "h-10 w-full rounded-lg border px-3 text-sm focus:outline-none",
            )}
          />
          {errorVisible("nombre") && (
            <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
              {errorVisible("nombre")}
            </p>
          )}
        </div>
      </form>
    </Modal>
  );
}
