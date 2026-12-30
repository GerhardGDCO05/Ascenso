"use client";

import { CampoReferencia } from "@/components/ui/campo-referencia";

import { useId, useMemo } from "react";
import { etiquetaEstadoCatalogo } from "@/components/evaluacion/etiquetas-dominio";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import type { ConvocatoriaAuxiliarOption } from "@/lib/api/ms-pos/types";

export interface SelectorConvocatoriaProps {
  id?: string;
  convocatorias: readonly ConvocatoriaAuxiliarOption[];
  programaBecaId?: string;
  excluirConvocatoriaIds?: readonly string[];
  valorId: string;
  onCambiar: (id: string, convocatoria: ConvocatoriaAuxiliarOption | null) => void;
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

export function SelectorConvocatoria({
  id,
  convocatorias,
  programaBecaId,
  excluirConvocatoriaIds,
  valorId,
  onCambiar,
  etiqueta = "Convocatoria",
  textoOpcional,
  obligatorio = false,
  deshabilitado = false,
  placeholder = "Buscar Convocatoria por nombre o código...",
  ariaLabel,
  mostrarEtiqueta = true,
  tamano = "md",
  className = "",
}: SelectorConvocatoriaProps) {
  const idGenerado = useId();
  const campoId = id ?? `selector-convocatoria-${idGenerado}`;

  const convocatoriasFiltradas = useMemo(() => {
    const excluidas = new Set(
      (excluirConvocatoriaIds ?? []).map((item) => item.trim().toLowerCase()).filter(Boolean),
    );
    const filtroPrograma = programaBecaId?.trim().toLowerCase() ?? "";

    return convocatorias.filter((conv) => {
      if (excluidas.has(conv.id.trim().toLowerCase())) {
        return false;
      }
      if (filtroPrograma && conv.programaBecaId.trim().toLowerCase() !== filtroPrograma) {
        return false;
      }
      return true;
    });
  }, [convocatorias, programaBecaId, excluirConvocatoriaIds]);

  const opciones = useMemo<OpcionCombobox<ConvocatoriaAuxiliarOption>[]>(
    () =>
      convocatoriasFiltradas.map((conv) => ({
        valor: conv.id,
        etiqueta: conv.nombre,
        detalle: `${conv.codigo} · ${etiquetaEstadoCatalogo(conv.estado)}`,
        textoBusqueda: `${conv.codigo} ${conv.nombre}`,
        meta: conv,
      })),
    [convocatoriasFiltradas],
  );

  const hayOpciones = opciones.length > 0;
  const hayCatalogoGeneral = convocatorias.length > 0;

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

      {hayOpciones ? (
        <ComboboxBuscable
          id={campoId}
          opciones={opciones}
          valor={valorId}
          onSeleccionar={(nuevoId, opcion) => onCambiar(nuevoId, opcion?.meta ?? null)}
          placeholder={placeholder}
          ariaLabel={ariaLabel ?? etiqueta}
          textoSinResultados="No se encontraron convocatorias coincidentes"
          deshabilitado={deshabilitado}
          tamano={tamano}
        />
      ) : (
        <div className="space-y-2">
          <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#64748B]">
            {hayCatalogoGeneral && programaBecaId?.trim()
              ? "No hay convocatorias disponibles para el programa elegido."
              : "Catálogo de convocatorias no disponible. Vuelve a intentarlo más tarde."}
          </p>
          {!hayCatalogoGeneral && (
            <CampoReferencia id={campoId} valor={valorId} entidad="Convocatoria"
            deshabilitado={deshabilitado} onCambiar={(id) => onCambiar(id, null)} />
          )}
        </div>
      )}
    </div>
  );
}
