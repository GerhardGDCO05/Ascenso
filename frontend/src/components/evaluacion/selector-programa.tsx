"use client";

import { CampoReferencia } from "@/components/ui/campo-referencia";

import { useId, useMemo } from "react";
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
      ) : (
        <div className="space-y-2">
          <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#64748B]">
            Catálogo de programas no disponible. Vuelve a intentarlo más tarde.
          </p>
          <CampoReferencia id={campoId} valor={valorId} entidad="Programa"
            deshabilitado={deshabilitado} onCambiar={(id) => onCambiar(id, null)} />
        </div>
      )}
    </div>
  );
}
