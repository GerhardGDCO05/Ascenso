"use client";

import { useId, useMemo } from "react";
import { Info, X } from "lucide-react";
import { etiquetaEstadoCatalogo } from "@/components/evaluacion/etiquetas-dominio";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import type { ProgramaAuxiliarOption } from "@/lib/api/ms-pos/types";

export interface SelectorProgramaProps {
  id?: string;
  programas: readonly ProgramaAuxiliarOption[];
  valorId: string;
  onCambiar: (id: string, programa: ProgramaAuxiliarOption | null) => void;
  etiqueta?: string;
  textoOpcional?: string;
  obligatorio?: boolean;
  deshabilitado?: boolean;
  placeholder?: string;
  ariaLabel?: string;
  mostrarEtiqueta?: boolean;
  permitirReferenciaManual?: boolean;
  tamano?: "sm" | "md";
  className?: string;
}

export function SelectorPrograma({
  id,
  programas,
  valorId,
  onCambiar,
  etiqueta = "Programa de Beca",
  textoOpcional,
  obligatorio = false,
  deshabilitado = false,
  placeholder = "Buscar Programa de Beca por nombre o código...",
  ariaLabel,
  mostrarEtiqueta = true,
  permitirReferenciaManual = true,
  tamano = "md",
  className = "",
}: SelectorProgramaProps) {
  const idGenerado = useId();
  const campoId = id ?? `selector-programa-${idGenerado}`;

  const opciones = useMemo<OpcionCombobox<ProgramaAuxiliarOption>[]>(
    () =>
      programas.map((programa) => ({
        valor: programa.id,
        etiqueta: programa.nombre,
        detalle: `${programa.codigo} · ${etiquetaEstadoCatalogo(programa.estado)}`,
        textoBusqueda: `${programa.codigo} ${programa.nombre}`,
        meta: programa,
      })),
    [programas],
  );

  const hayCatalogo = opciones.length > 0;

  return (
    <div className={className}>
      {mostrarEtiqueta && (
        <label
          htmlFor={campoId}
          className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
        >
          {etiqueta}
          {obligatorio && <span className="ml-0.5 text-[#EF4444]">*</span>}
          {!obligatorio && textoOpcional && (
            <span className="ml-1 font-normal text-[#64748B]">({textoOpcional})</span>
          )}
        </label>
      )}

      {hayCatalogo ? (
        <ComboboxBuscable
          id={campoId}
          opciones={opciones}
          valor={valorId}
          onSeleccionar={(nuevoId, opcion) => onCambiar(nuevoId, opcion?.meta ?? null)}
          placeholder={placeholder}
          ariaLabel={ariaLabel ?? etiqueta}
          textoSinResultados="No se encontraron programas coincidentes"
          deshabilitado={deshabilitado}
          tamano={tamano}
        />
      ) : permitirReferenciaManual ? (
        <div className="space-y-1.5">
          <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3 py-2 text-[11px] text-[#1E40AF]">
            <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
            <span>
              El catálogo de Programas de Beca no está disponible en este momento. Puedes ingresar
              la referencia del programa para continuar.
            </span>
          </div>
          <div className="relative">
            <input
              id={campoId}
              type="text"
              disabled={deshabilitado}
              value={valorId}
              onChange={(event) => onCambiar(event.target.value, null)}
              placeholder="Ingresa la referencia del Programa de Beca"
              aria-label={ariaLabel ?? `Referencia de ${etiqueta}`}
              className={`w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] pr-8 pl-3 font-mono text-[#0F172A] placeholder:font-sans placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60 ${
                tamano === "sm" ? "py-1.5 text-xs" : "py-2 text-xs"
              }`}
            />
            {!deshabilitado && valorId.length > 0 && (
              <button
                type="button"
                onClick={() => onCambiar("", null)}
                aria-label="Limpiar referencia del Programa de Beca"
                className="absolute top-1/2 right-2 -translate-y-1/2 rounded p-1 text-[#94A3B8] hover:bg-[#F1F5F9] hover:text-[#475569]"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            )}
          </div>
        </div>
      ) : (
        <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#64748B]">
          Catálogo de Programas de Beca no disponible.
        </p>
      )}
    </div>
  );
}
