"use client";

import { CampoReferencia } from "@/components/ui/campo-referencia";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useEffect, useId, useMemo, useState } from "react";
import { Info, Loader2 } from "lucide-react";
import {
  formatearNombreUsuarioInterno,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { Skeleton } from "@/components/ui/skeleton";
import type { UsuarioInternoResumenDto } from "@/lib/api/ms-plt/types";

export interface UsuarioInternoSeleccionado {
  usuarioId: string | null;
  subjectId: string;
  nombreCompleto: string;
  emailLogin: string;
}

export interface SelectorUsuarioInternoProps {
  id?: string;
  valorSubjectId: string;
  onCambiar: (subjectId: string, usuario: UsuarioInternoSeleccionado | null) => void;
  habilitado?: boolean;
  codigoRol?: string;
  programaId?: string;
  excluirSubjectIds?: readonly string[];
  etiqueta?: string;
  obligatorio?: boolean;
  deshabilitado?: boolean;
  placeholder?: string;
  ariaLabel?: string;
  mostrarEtiqueta?: boolean;
  className?: string;
}

export function SelectorUsuarioInterno({
  id,
  valorSubjectId,
  onCambiar,
  habilitado = true,
  codigoRol,
  programaId,
  excluirSubjectIds,
  etiqueta = "Persona responsable",
  obligatorio = false,
  deshabilitado = false,
  placeholder = "Buscar por nombre, apellido o correo...",
  ariaLabel,
  mostrarEtiqueta = true,
  className = "",
}: SelectorUsuarioInternoProps) {
  const idGenerado = useId();
  const campoId = id ?? `selector-usuario-interno-${idGenerado}`;

  const {
    usuarios,
    cargando,
    degradado,
    recargar,
    parcial,
    resolviendoSubjectId,
    obtenerNombrePorSubjectId,
    resolverSubjectId,
  } = useDirectorioUsuarios({
    habilitado,
    codigoRol,
    programaId,
    excluirSubjectIds,
  });

  const [usuarioElegidoId, setUsuarioElegidoId] = useState("");
  const [etiquetaElegida, setEtiquetaElegida] = useState("");
  const [avisoResolucion, setAvisoResolucion] = useState<string | null>(null);

  useEffect(() => {
    if (!valorSubjectId.trim()) {
      setUsuarioElegidoId("");
      setEtiquetaElegida("");
      return;
    }
    const nombreConocido = obtenerNombrePorSubjectId(valorSubjectId);
    if (nombreConocido) {
      setEtiquetaElegida(nombreConocido);
    }
  }, [valorSubjectId, obtenerNombrePorSubjectId]);

  const excluidosSet = useMemo(() => {
    const conjunto = new Set<string>();
    for (const item of excluirSubjectIds ?? []) {
      const limpio = item.trim().toLowerCase();
      if (limpio) {
        conjunto.add(limpio);
      }
    }
    return conjunto;
  }, [excluirSubjectIds]);

  const opciones = useMemo<OpcionCombobox<UsuarioInternoResumenDto>[]>(
    () =>
      usuarios.map((usuario) => {
        const nombreCompleto = formatearNombreUsuarioInterno(usuario);
        return {
          valor: usuario.id,
          etiqueta: nombreCompleto,
          detalle: textoVisible(usuario.emailLogin),
          textoBusqueda: `${usuario.nombres} ${usuario.apellidos} ${usuario.emailLogin}`,
          meta: usuario,
        };
      }),
    [usuarios],
  );

  async function manejarSeleccion(
    nuevoUsuarioId: string,
    opcion: OpcionCombobox<UsuarioInternoResumenDto> | null,
  ) {
    setAvisoResolucion(null);

    if (!nuevoUsuarioId || !opcion?.meta) {
      setUsuarioElegidoId("");
      setEtiquetaElegida("");
      onCambiar("", null);
      return;
    }

    const nombreCompleto = opcion.etiqueta;
    setUsuarioElegidoId(nuevoUsuarioId);
    setEtiquetaElegida(nombreCompleto);

    const subjectId = await resolverSubjectId(nuevoUsuarioId);
    if (!subjectId) {
      setAvisoResolucion(
        "No se pudo verificar a la persona elegida. Selecciona otra opción o vuelve a intentarlo.",
      );
      setUsuarioElegidoId("");
      setEtiquetaElegida("");
      onCambiar("", null);
      return;
    }

    if (excluidosSet.has(subjectId.toLowerCase())) {
      setAvisoResolucion("Esta persona no es elegible para esta selección.");
      setUsuarioElegidoId("");
      setEtiquetaElegida("");
      onCambiar("", null);
      return;
    }

    onCambiar(subjectId, {
      usuarioId: nuevoUsuarioId,
      subjectId,
      nombreCompleto,
      emailLogin: opcion.meta.emailLogin,
    });
  }

  const etiquetaMostrada =
    etiquetaElegida ||
    obtenerNombrePorSubjectId(valorSubjectId) ||
    (valorSubjectId ? referenciaVisible(valorSubjectId, "Persona") : "");

  return (
    <div className={className}>
      {mostrarEtiqueta && (
        <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
          <label htmlFor={campoId} className="text-xs font-semibold text-[#0F172A]">
            {etiqueta}
            {obligatorio && <span className="ml-0.5 text-[#EF4444]">*</span>}
          </label>
        </div>
      )}

      {cargando ? (
        <Skeleton className="h-10 w-full rounded-lg" />
      ) : degradado ? (
        <div className="space-y-2">
          <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3 py-2 text-[11px] text-[#1E40AF]">
            <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
            <span>
              {avisoResolucion ??
                "El directorio de usuarios internos no está disponible en este momento."}
            </span>
          </div>

          <CampoReferencia
            id={campoId}
            entidad="Persona"
            valor={valorSubjectId}
            etiqueta={etiquetaMostrada}
            deshabilitado={deshabilitado}
            onCambiar={(id) => {
              if (id && excluidosSet.has(id)) {
                setAvisoResolucion("Esta persona no es elegible para esta selección.");
                return;
              }
              setAvisoResolucion(null);
              setUsuarioElegidoId("");
              setEtiquetaElegida("");
              onCambiar(id, null);
            }}
          />
          <button
            type="button"
            disabled={deshabilitado}
            onClick={recargar}
            className="text-xs font-semibold text-[#EA580C] hover:underline"
          >
            Reintentar consulta del directorio
          </button>
        </div>
      ) : (
        <div className="space-y-1.5">
          <ComboboxBuscable
            id={campoId}
            opciones={opciones}
            valor={usuarioElegidoId}
            etiquetaSeleccionada={etiquetaMostrada}
            onSeleccionar={(nuevoId, opcion) => {
              void manejarSeleccion(nuevoId, opcion);
            }}
            placeholder={placeholder}
            ariaLabel={ariaLabel ?? etiqueta}
            textoSinResultados="Sin coincidencias en el directorio"
            deshabilitado={deshabilitado}
          />

          {resolviendoSubjectId && (
            <p className="inline-flex items-center gap-1.5 text-[11px] text-[#64748B]">
              <Loader2 className="h-3 w-3 animate-spin text-[#F97316]" />
              Resolviendo datos de la persona seleccionada…
            </p>
          )}

          {avisoResolucion && (
            <p role="alert" className="text-[11px] font-medium text-[#B45309]">
              {avisoResolucion}
            </p>
          )}

          {parcial && (
            <p className="text-[11px] text-[#64748B]">
              Mostrando los primeros 100 usuarios activos del directorio.
            </p>
          )}
        </div>
      )}
    </div>
  );
}
