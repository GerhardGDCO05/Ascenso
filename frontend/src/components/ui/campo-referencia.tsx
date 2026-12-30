"use client";

import { useState } from "react";
import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { leerReferencia } from "@/lib/referencia-ruta";

interface CampoReferenciaProps {
  id?: string;
  valor: string;
  entidad: string;
  etiqueta?: string;
  deshabilitado?: boolean;
  tipoEnlace?: "comite";
  onCambiar: (valor: string) => void;
}

// Alternativa cuando falta el catálogo. El valor válido se entrega al formulario
// y se sustituye en pantalla por una etiqueta, incluso si vino de otra vista.
export function CampoReferencia({
  id, valor, entidad, etiqueta, deshabilitado, tipoEnlace, onCambiar,
}: CampoReferenciaProps) {
  const [invalida, setInvalida] = useState(false);
  if (valor) {
    return (
      <div className="flex items-center gap-2 text-xs">
        <span>{textoVisible(etiqueta) || referenciaVisible(valor, entidad)}</span>
        <button id={id} type="button" disabled={deshabilitado}
          className="font-semibold text-[#C2410C] hover:underline"
          onClick={() => { setInvalida(false); onCambiar(""); }}>
          Quitar referencia
        </button>
      </div>
    );
  }
  return (
    <div className="space-y-1">
      <input
        id={id}
        type="text"
        autoComplete="off"
        aria-label={`Referencia de ${entidad.toLowerCase()}`}
        aria-invalid={invalida}
        placeholder={tipoEnlace ? "Pega el enlace o la referencia" : "Pega la referencia compartida"}
        disabled={deshabilitado}
        className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs"
        value=""
        onChange={(event) => {
          const referencia = leerReferencia(event.target.value, tipoEnlace);
          setInvalida(!referencia);
          if (referencia) onCambiar(referencia);
        }}
      />
      {invalida && <p role="alert" className="text-xs text-[#B45309]">Pega la referencia completa para continuar.</p>}
    </div>
  );
}
