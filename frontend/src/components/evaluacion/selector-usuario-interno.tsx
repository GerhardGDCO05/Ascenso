"use client";

import { useEffect, useId, useMemo, useState } from "react";
import { Info, Loader2, UserCheck, X } from "lucide-react";
import {
  formatearNombreUsuarioInterno,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { Skeleton } from "@/components/ui/skeleton";
import type { UsuarioInternoResumenDto } from "@/lib/api/ms-plt/types";
import { esGuidValido, truncarGuid } from "@/lib/api/ms-prg/formatters";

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
  etiquetaManual?: string;
  obligatorio?: boolean;
  deshabilitado?: boolean;
  placeholder?: string;
  ariaLabel?: string;
  mostrarEtiqueta?: boolean;
  usuarioActual?: {
    subjectId?: string | null;
    nombre?: string | null;
  };
  mostrarAccionUsuarioActual?: boolean;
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
  etiquetaManual = "Identificador de la persona",
  obligatorio = false,
  deshabilitado = false,
  placeholder = "Buscar por nombre, apellido o correo...",
  ariaLabel,
  mostrarEtiqueta = true,
  usuarioActual,
  mostrarAccionUsuarioActual = false,
  className = "",
}: SelectorUsuarioInternoProps) {
  const idGenerado = useId();
  const campoId = id ?? `selector-usuario-interno-${idGenerado}`;

  const {
    usuarios,
    cargando,
    degradado,
    parcial,
    resolviendoSubjectId,
    obtenerNombrePorSubjectId,
    resolverSubjectId,
    registrarNombre,
  } = useDirectorioUsuarios({
    habilitado,
    codigoRol,
    programaId,
    excluirSubjectIds,
  });

  const [usuarioElegidoId, setUsuarioElegidoId] = useState("");
  const [etiquetaElegida, setEtiquetaElegida] = useState("");
  const [forzarManual, setForzarManual] = useState(false);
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
          detalle: usuario.emailLogin,
          textoBusqueda: `${usuario.nombres} ${usuario.apellidos} ${usuario.emailLogin}`,
          meta: usuario,
        };
      }),
    [usuarios],
  );

  const usarModoManual = degradado || forzarManual;
  const puedeUsarUsuarioActual =
    mostrarAccionUsuarioActual &&
    Boolean(usuarioActual?.subjectId && esGuidValido(usuarioActual.subjectId));

  function aplicarUsuarioActual() {
    const subjectId = usuarioActual?.subjectId?.trim() ?? "";
    if (!esGuidValido(subjectId)) {
      return;
    }

    const nombre = usuarioActual?.nombre?.trim() || "Mi usuario actual";
    registrarNombre(subjectId, nombre);
    setAvisoResolucion(null);
    setUsuarioElegidoId("");
    setEtiquetaElegida(nombre);
    onCambiar(subjectId, {
      usuarioId: null,
      subjectId,
      nombreCompleto: nombre,
      emailLogin: "",
    });
  }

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
        "No fue posible resolver el identificador de sesión de la persona elegida. Puedes seleccionar otra opción o ingresarlo manualmente.",
      );
      setForzarManual(true);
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
    (valorSubjectId ? truncarGuid(valorSubjectId) : "");

  return (
    <div className={className}>
      {mostrarEtiqueta && (
        <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
          <label htmlFor={campoId} className="text-xs font-semibold text-[#0F172A]">
            {usarModoManual ? etiquetaManual : etiqueta}
            {obligatorio && <span className="ml-0.5 text-[#EF4444]">*</span>}
          </label>

          {puedeUsarUsuarioActual && (
            <button
              type="button"
              disabled={deshabilitado || resolviendoSubjectId}
              onClick={aplicarUsuarioActual}
              className="inline-flex items-center gap-1 text-[11px] font-medium text-[#EA580C] hover:underline disabled:opacity-50"
            >
              <UserCheck className="h-3 w-3" />
              Usar mi usuario actual
            </button>
          )}
        </div>
      )}

      {cargando ? (
        <Skeleton className="h-10 w-full rounded-lg" />
      ) : usarModoManual ? (
        <div className="space-y-2">
          <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3 py-2 text-[11px] text-[#1E40AF]">
            <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
            <span>
              {avisoResolucion ??
                "El directorio de usuarios internos no está disponible en este momento. Puedes ingresar el identificador de la persona para continuar."}
            </span>
          </div>

          <div className="relative">
            <input
              id={campoId}
              type="text"
              disabled={deshabilitado}
              value={valorSubjectId}
              onChange={(event) => {
                setAvisoResolucion(null);
                onCambiar(event.target.value, null);
              }}
              placeholder={`Ingresa el ${etiquetaManual.toLowerCase()}`}
              aria-label={ariaLabel ?? etiquetaManual}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-2 pr-8 pl-3 font-mono text-xs text-[#0F172A] placeholder:font-sans placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
            />
            {!deshabilitado && valorSubjectId.length > 0 && (
              <button
                type="button"
                onClick={() => onCambiar("", null)}
                aria-label={`Limpiar ${etiquetaManual.toLowerCase()}`}
                className="absolute top-1/2 right-2 -translate-y-1/2 rounded p-1 text-[#94A3B8] hover:bg-[#F1F5F9] hover:text-[#475569]"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            )}
          </div>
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
