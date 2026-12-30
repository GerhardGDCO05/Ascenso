"use client";

import { useState } from "react";
import { Link2 } from "lucide-react";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

export function CopiarEnlace({ tipo, id }: { tipo: "comite" | "rubrica"; id: string }) {
  const [estado, setEstado] = useState<"inicial" | "copiado" | "error">("inicial");
  if (!esGuidValido(id)) return null;
  const enlace = `/${tipo}s?${tipo}Id=${referenciaRuta(id)}`;

  async function copiar() {
    try {
      await navigator.clipboard.writeText(new URL(enlace, window.location.origin).href);
      setEstado("copiado");
    } catch {
      setEstado("error");
    }
  }

  if (estado === "error") {
    return (
      <a href={enlace} target="_blank" rel="noopener noreferrer" className="text-[#EA580C] underline">
        Abrir en otra pestaña para copiar el enlace
      </a>
    );
  }

  return (
    <button
      type="button"
      onClick={copiar}
      className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
    >
      <Link2 aria-hidden="true" className="h-3.5 w-3.5" />
      <span aria-live="polite">{estado === "copiado" ? "Enlace copiado" : "Copiar enlace"}</span>
    </button>
  );
}
