"use client";

import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react";
import { History, Info, X } from "lucide-react";
import { etiquetaEstadoPostulacion } from "@/components/evaluacion/etiquetas-dominio";
import {
  leerHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { formatearFechaCorta } from "@/components/postulante/postulante-formatters";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import type { EstadoPostulacionCodigo } from "@/lib/api/ms-pos/postulante.types";
import { listarPostulacionesEquipo } from "@/lib/api/ms-pos/revision-postulaciones.service";
import type { PostulacionEquipoResumenDto } from "@/lib/api/ms-pos/revision-postulaciones.types";
import { truncarGuid } from "@/lib/api/ms-prg/formatters";

const DEBOUNCE_BUSQUEDA_MS = 275;
const REGEX_CARACTERES_CODIGO = /^[A-Za-z0-9-]+$/;

export interface OpcionPostulacion {
  id: string;
  codigoPostulacion: string;
  estado: EstadoPostulacionCodigo | string;
  fechaEnvio: string;
  convocatoriaId: string;
}

export interface SelectorPostulacionProps {
  id?: string;
  valorId: string;
  onCambiar: (id: string, postulacion: OpcionPostulacion | null) => void;
  convocatoriaId?: string;
  estado?: EstadoPostulacionCodigo | "";
  etiqueta?: string;
  obligatorio?: boolean;
  deshabilitado?: boolean;
  placeholder?: string;
  ariaLabel?: string;
  mostrarEtiqueta?: boolean;
  historialReciente?: readonly HistorialSupervisionItem[];
  className?: string;
}

/**
 * Mapeo estricto de confidencialidad (evaluación ciega):
 * extrae únicamente campos no personales de la postulación para que ningún dato
 * del postulante ingrese al estado React, al historial ni al DOM.
 */
function mapearPostulacionConfidencial(item: PostulacionEquipoResumenDto): OpcionPostulacion {
  return {
    id: item.id,
    codigoPostulacion: item.codigoPostulacion,
    estado: item.estado,
    fechaEnvio: item.fechaEnvio,
    convocatoriaId: item.convocatoriaId,
  };
}

export function SelectorPostulacion({
  id,
  valorId,
  onCambiar,
  convocatoriaId,
  estado,
  etiqueta = "Código de postulación",
  obligatorio = false,
  deshabilitado = false,
  placeholder = "Busca por código de postulación...",
  ariaLabel,
  mostrarEtiqueta = true,
  historialReciente,
  className = "",
}: SelectorPostulacionProps) {
  const idGenerado = useId();
  const campoId = id ?? `selector-postulacion-${idGenerado}`;

  const [resultados, setResultados] = useState<OpcionPostulacion[]>([]);
  const [seleccionada, setSeleccionada] = useState<OpcionPostulacion | null>(null);
  const [cargando, setCargando] = useState(false);
  const [degradado, setDegradado] = useState(false);
  const [notaBusqueda, setNotaBusqueda] = useState<string | null>(null);
  const [historialLocal, setHistorialLocal] = useState<HistorialSupervisionItem[]>([]);

  const degradadoRef = useRef(false);
  const solicitudRef = useRef(0);
  const debounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const abortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    if (historialReciente !== undefined) {
      return;
    }
    setHistorialLocal(leerHistorialSupervision());
  }, [historialReciente, degradado]);

  useEffect(() => {
    return () => {
      if (debounceRef.current) {
        clearTimeout(debounceRef.current);
      }
      abortRef.current?.abort();
    };
  }, []);

  useEffect(() => {
    if (!valorId.trim()) {
      setSeleccionada(null);
    }
  }, [valorId]);

  const ejecutarConsulta = useCallback(
    async (busqueda?: string) => {
      if (degradadoRef.current) {
        return;
      }

      abortRef.current?.abort();
      const controller = new AbortController();
      abortRef.current = controller;
      const solicitudId = ++solicitudRef.current;

      setCargando(true);
      try {
        const respuesta = await listarPostulacionesEquipo(
          {
            busqueda: busqueda || undefined,
            convocatoriaId: convocatoriaId?.trim() || undefined,
            estado: estado || undefined,
            pagina: 1,
            tamanioPagina: 10,
          },
          controller.signal,
        );

        if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
          return;
        }

        const confidenciales = respuesta.elementos.map(mapearPostulacionConfidencial);
        setResultados(confidenciales);
      } catch {
        if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
          return;
        }
        degradadoRef.current = true;
        setDegradado(true);
        setResultados([]);
      } finally {
        if (!controller.signal.aborted && solicitudRef.current === solicitudId) {
          setCargando(false);
        }
      }
    },
    [convocatoriaId, estado],
  );

  const manejarBusqueda = useCallback(
    (terminoCrudo: string) => {
      if (degradadoRef.current) {
        return;
      }

      if (debounceRef.current) {
        clearTimeout(debounceRef.current);
        debounceRef.current = null;
      }

      const limpio = terminoCrudo.trim();
      if (limpio.length === 0) {
        setNotaBusqueda(null);
        void ejecutarConsulta(undefined);
        return;
      }

      if (!REGEX_CARACTERES_CODIGO.test(limpio)) {
        setNotaBusqueda("Usa únicamente caracteres del código de postulación (letras, números o guiones).");
        return;
      }

      if (limpio.length < 2) {
        setNotaBusqueda("Escribe al menos 2 caracteres del código para buscar.");
        return;
      }

      setNotaBusqueda(null);
      debounceRef.current = setTimeout(() => {
        void ejecutarConsulta(limpio);
      }, DEBOUNCE_BUSQUEDA_MS);
    },
    [ejecutarConsulta],
  );

  const opciones = useMemo<OpcionCombobox<OpcionPostulacion>[]>(
    () =>
      resultados.map((item) => ({
        valor: item.id,
        etiqueta: item.codigoPostulacion,
        detalle: `${etiquetaEstadoPostulacion(item.estado)} · Enviada ${formatearFechaCorta(item.fechaEnvio)}`,
        textoBusqueda: item.codigoPostulacion,
        meta: item,
      })),
    [resultados],
  );

  const historialDisponible = historialReciente ?? historialLocal;
  const etiquetaActual = useMemo(() => {
    if (seleccionada && seleccionada.id === valorId) {
      return seleccionada.codigoPostulacion;
    }
    const enResultados = resultados.find((item) => item.id === valorId);
    if (enResultados) {
      return enResultados.codigoPostulacion;
    }
    const enHistorial = historialDisponible.find(
      (item) => item.postulacionId.toLowerCase() === valorId.trim().toLowerCase(),
    );
    if (enHistorial?.codigoPostulacion) {
      return enHistorial.codigoPostulacion;
    }
    return valorId ? truncarGuid(valorId) : "";
  }, [seleccionada, resultados, historialDisponible, valorId]);

  if (degradado) {
    return (
      <div className={className}>
        {mostrarEtiqueta && (
          <label
            htmlFor={campoId}
            className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
          >
            Referencia de la postulación
            {obligatorio && <span className="ml-0.5 text-[#EF4444]">*</span>}
          </label>
        )}

        <div className="space-y-2">
          <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3 py-2 text-[11px] text-[#1E40AF]">
            <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
            <span>
              El buscador de postulaciones no está disponible para tu perfil en este momento.
              Ingresa la referencia de la postulación o elige una consulta reciente.
            </span>
          </div>

          <div className="relative">
            <input
              id={campoId}
              type="text"
              disabled={deshabilitado}
              value={valorId}
              onChange={(event) => onCambiar(event.target.value, null)}
              placeholder="Ingresa la referencia de la postulación"
              aria-label={ariaLabel ?? "Referencia de la postulación"}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-2 pr-8 pl-3 font-mono text-xs text-[#0F172A] placeholder:font-sans placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
            />
            {!deshabilitado && valorId.length > 0 && (
              <button
                type="button"
                onClick={() => onCambiar("", null)}
                aria-label="Limpiar referencia de la postulación"
                className="absolute top-1/2 right-2 -translate-y-1/2 rounded p-1 text-[#94A3B8] hover:bg-[#F1F5F9] hover:text-[#475569]"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            )}
          </div>

          {historialDisponible.length > 0 && (
            <div className="space-y-1.5">
              <span className="inline-flex items-center gap-1 text-[11px] font-medium text-[#64748B]">
                <History className="h-3 w-3 text-[#F97316]" />
                Postulaciones recientes
              </span>
              <div className="flex flex-wrap gap-1.5">
                {historialDisponible.map((item) => {
                  const activa =
                    valorId.trim().toLowerCase() === item.postulacionId.toLowerCase();
                  return (
                    <button
                      key={item.postulacionId}
                      type="button"
                      disabled={deshabilitado}
                      onClick={() => onCambiar(item.postulacionId, null)}
                      className={`rounded-md border px-2.5 py-1 text-[11px] font-medium transition-colors disabled:opacity-50 ${
                        activa
                          ? "border-[#FED7AA] bg-[#FFF7ED] text-[#9A3412]"
                          : "border-[#E2E8F0] bg-white text-[#475569] hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
                      }`}
                    >
                      {item.codigoPostulacion || truncarGuid(item.postulacionId)}
                    </button>
                  );
                })}
              </div>
            </div>
          )}
        </div>
      </div>
    );
  }

  return (
    <div className={className}>
      {mostrarEtiqueta && (
        <label
          htmlFor={campoId}
          className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
        >
          {etiqueta}
          {obligatorio && <span className="ml-0.5 text-[#EF4444]">*</span>}
        </label>
      )}

      <ComboboxBuscable
        id={campoId}
        opciones={opciones}
        valor={valorId}
        etiquetaSeleccionada={etiquetaActual}
        onSeleccionar={(nuevoId, opcion) => {
          setSeleccionada(opcion?.meta ?? null);
          setNotaBusqueda(null);
          onCambiar(nuevoId, opcion?.meta ?? null);
        }}
        onBuscar={manejarBusqueda}
        filtrarEnCliente={false}
        cargando={cargando}
        textoCargando="Buscando…"
        textoSinResultados={notaBusqueda ?? "Sin coincidencias"}
        placeholder={placeholder}
        ariaLabel={ariaLabel ?? etiqueta}
        deshabilitado={deshabilitado}
      />

      {notaBusqueda && (
        <p className="mt-1 text-[11px] text-[#64748B]">{notaBusqueda}</p>
      )}
    </div>
  );
}
