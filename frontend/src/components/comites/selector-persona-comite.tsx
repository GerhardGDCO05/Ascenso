"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useEffect, useState } from "react";
import { UserCheck, X } from "lucide-react";
import { ComboboxBuscable } from "@/components/ui/combobox-buscable";
import { registrarNombreEnDirectorioMemoria } from "@/components/evaluacion/use-directorio-usuarios";
import { consultarDirectorioComite, type PersonaComite } from "@/lib/api/ms-plt/directorio-comite.service";
import { ApiProblemError } from "@/lib/api/problem-details";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export function usePersonasComite(programaId?: string, documento?: string) {
  const [personas, setPersonas] = useState<PersonaComite[]>([]);
  const [estado, setEstado] = useState<"cargando" | "error" | "listo">("listo");
  const [mensaje, setMensaje] = useState("");
  const [intento, setIntento] = useState(0);
  useEffect(() => {
    setPersonas([]);
    if (!programaId || !esGuidValido(programaId)) return;
    const controller = new AbortController();
    setEstado("cargando");
    const timer = setTimeout(async () => {
      try {
        const datos = await consultarDirectorioComite(programaId, controller.signal, documento);
        if (controller.signal.aborted) return;
        for (const persona of datos) {
          registrarNombreEnDirectorioMemoria(persona.subjectId, persona.nombre);
        }
        setPersonas(datos);
        setEstado("listo");
      } catch (error) {
        if (controller.signal.aborted) return;
        const status = error instanceof ApiProblemError ? error.status : 0;
        setMensaje(status === 401
          ? "Vuelve a iniciar sesión con el segundo factor para consultar el directorio."
          : status === 403
            ? "No tienes permiso para consultar el directorio de este programa."
            : "No se pudo consultar el directorio.");
        setEstado("error");
      }
    }, documento ? 350 : 0);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [programaId, documento, intento]);
  return { personas, estado, mensaje, reintentar: () => setIntento((i) => i + 1) };
}

interface Props {
  id: string;
  programaId: string;
  etiqueta: string;
  valor: string;
  onCambiar: (subjectId: string) => void;
  deshabilitado: boolean;
  jefatura?: boolean;
  excluir?: string[];
  usuarioActualId?: string;
  usuarioActualNombre?: string | null;
}

export function SelectorPersonaComite({
  id, programaId, etiqueta, valor, onCambiar, deshabilitado, jefatura,
  excluir = [], usuarioActualId, usuarioActualNombre,
}: Props) {
  const [busqueda, setBusqueda] = useState("");
  const [seleccion, setSeleccion] = useState({ id: "", nombre: "" });
  const termino = busqueda.trim();
  const documento = /^[vVeE]?-?\d{5,12}$/.test(termino) ? termino : undefined;
  const { personas, estado, mensaje, reintentar } = usePersonasComite(programaId, documento);
  const disponibles = personas.filter((p) => (jefatura || p.esEvaluador) &&
    !excluir.some((s) => s.toLowerCase() === p.subjectId.toLowerCase()));
  const opciones = disponibles.map((p) => ({
    valor: p.subjectId,
    etiqueta: textoVisible(p.nombre, referenciaVisible(p.subjectId, "Persona")),
    detalle: [textoVisible(p.usuario), textoVisible(p.correo)].filter(Boolean).join(" · "),
    textoBusqueda: [p.nombre, p.usuario, p.correo].join(" "),
  }));
  const actual = disponibles.find((p) => p.subjectId === usuarioActualId);
  const propio = usuarioActualNombre?.trim();
  const nombrePropio = propio && !esGuidValido(propio) ? propio : "Mi usuario actual";
  function seleccionar(subject: string, nombre: string) {
    setBusqueda("");
    setSeleccion({ id: subject, nombre: textoVisible(nombre, "Persona seleccionada") });
    registrarNombreEnDirectorioMemoria(subject, nombre);
    onCambiar(subject);
  }

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <label htmlFor={id} className="text-xs font-semibold text-[#0F172A]">
          {etiqueta} <span className="text-[#EF4444]">*</span>
        </label>
        {usuarioActualId && esGuidValido(usuarioActualId) && (jefatura || actual) && (
          <button type="button" disabled={deshabilitado}
            onClick={() => seleccionar(usuarioActualId, actual?.nombre || nombrePropio)}
            className="inline-flex items-center gap-1 text-[11px] font-medium text-[#EA580C] hover:underline">
            <UserCheck className="h-3 w-3" /> Usar mi usuario actual
          </button>
        )}
      </div>
      {valor ? (
        <div className="flex items-center rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm">
          <input id={id} className="min-w-0 flex-1" readOnly
            value={seleccion.id === valor ? seleccion.nombre : "Persona seleccionada"} />
          <button type="button" aria-label="Cambiar persona" disabled={deshabilitado}
            onClick={() => seleccionar("", "")}><X className="h-4 w-4" /></button>
        </div>
      ) : (
        <>
          <ComboboxBuscable id={id} opciones={opciones} valor="" onBuscar={setBusqueda}
            filtrarEnCliente={!documento} cargando={estado === "cargando"}
            onSeleccionar={(subject, opcion) => seleccionar(subject, opcion?.etiqueta ?? "")}
            placeholder="Buscar por nombre, usuario, correo o cédula"
            ariaLabel={etiqueta} deshabilitado={deshabilitado || !esGuidValido(programaId)}
            textoSinResultados="Sin coincidencias disponibles para este programa" />
          {!esGuidValido(programaId) ? (
            <p className="text-xs text-[#64748B]">Selecciona un programa para buscar personas.</p>
          ) : estado === "error" && (
            <p role="alert" className="text-xs text-[#B45309]">
              {mensaje}{" "}
              <button type="button" onClick={reintentar} className="underline">Reintentar</button>
            </p>
          )}
        </>
      )}
    </div>
  );
}
