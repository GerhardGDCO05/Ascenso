"use client";

import { useEffect, useState } from "react";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { referenciaVisible, textoVisible } from "@/lib/presentacion";

function esIdPeriodo(valor: string) {
  return esGuidValido(valor) || /^[a-f0-9]{32}$/i.test(valor.trim());
}

// MS-PRG admite tanto códigos de periodo como identificadores del catálogo de MS-PLT.
export function usePeriodosPrograma(ids: (string | null | undefined)[]) {
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const necesitaCatalogo = ids.some((id) => id && esIdPeriodo(id));
  useEffect(() => {
    if (!necesitaCatalogo) return;
    let activo = true;
    void listarPeriodosAcademicos()
      .then((lista) => {
        if (activo) setPeriodos(lista);
      })
      .catch(() => {
        // La consulta de programas sigue disponible con referencias legibles.
      });
    return () => {
      activo = false;
    };
  }, [necesitaCatalogo]);
  return periodos;
}

function clavePeriodo(id: string) {
  return id.trim().replaceAll("-", "").toLowerCase();
}

export function nombrePeriodo(periodos: PeriodoAcademicoDto[], id: string) {
  const clave = clavePeriodo(id);
  const periodo = periodos.find((p) => clavePeriodo(p.id) === clave);
  return textoVisible(periodo?.codigo ?? id, referenciaVisible(id, "Periodo"));
}

export function CampoPeriodoPrograma({
  periodos,
  valor,
  onChange,
  className,
}: {
  periodos: PeriodoAcademicoDto[];
  valor: string;
  onChange: (valor: string) => void;
  className: string;
}) {
  if (!esIdPeriodo(valor)) {
    return (
      <input
        required
        aria-label="Código del periodo académico"
        value={valor}
        onChange={(e) => onChange(e.target.value)}
        placeholder="2026-2"
        className={className}
      />
    );
  }
  return (
    <select
      required
      aria-label="Periodo académico"
      value={valor}
      onChange={(e) => onChange(e.target.value)}
      className={className}
    >
      <option value={valor}>{nombrePeriodo(periodos, valor)}</option>
      {periodos
        .filter((p) => clavePeriodo(p.id) !== clavePeriodo(valor))
        .map((p) => (
          <option key={p.id} value={p.id}>
            {textoVisible(p.codigo, referenciaVisible(p.id, "Periodo"))}
          </option>
        ))}
      <option value="">Ingresar otro código de periodo</option>
    </select>
  );
}
