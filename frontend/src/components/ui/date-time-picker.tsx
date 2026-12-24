"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { Calendar, ChevronDown, ChevronLeft, ChevronRight, Clock } from "lucide-react";

export interface DateTimePickerProps {
  id?: string;
  value: string;
  onChange: (value: string) => void;
  minDate?: Date;
  maxDate?: Date;
  placeholder?: string;
  disabled?: boolean;
}

const MESES_ES = [
  "Enero",
  "Febrero",
  "Marzo",
  "Abril",
  "Mayo",
  "Junio",
  "Julio",
  "Agosto",
  "Septiembre",
  "Octubre",
  "Noviembre",
  "Diciembre",
] as const;

const MESES_CORTOS_ES = [
  "ene",
  "feb",
  "mar",
  "abr",
  "may",
  "jun",
  "jul",
  "ago",
  "sep",
  "oct",
  "nov",
  "dic",
] as const;

const DIAS_SEMANA = ["Dom", "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb"] as const;

const HORAS_12 = Array.from({ length: 12 }, (_, idx) => idx + 1);
const MINUTOS_BASE = [0, 15, 30, 45, 59] as const;

function pad2(n: number): string {
  return String(n).padStart(2, "0");
}

function inicioDelDia(fecha: Date): Date {
  return new Date(fecha.getFullYear(), fecha.getMonth(), fecha.getDate(), 0, 0, 0, 0);
}

function finDelDia(fecha: Date): Date {
  return new Date(fecha.getFullYear(), fecha.getMonth(), fecha.getDate(), 23, 59, 59, 999);
}

function parsearValorLocal(valor: string): Date | null {
  if (!valor) return null;
  const match = valor.match(/^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/);
  if (match) {
    const anio = Number(match[1]);
    const mes = Number(match[2]) - 1;
    const dia = Number(match[3]);
    const hora = Number(match[4]);
    const minuto = Number(match[5]);
    const fecha = new Date(anio, mes, dia, hora, minuto, 0, 0);
    return Number.isNaN(fecha.getTime()) ? null : fecha;
  }
  const fallback = new Date(valor);
  return Number.isNaN(fallback.getTime()) ? null : fallback;
}

function serializarValorLocal(fecha: Date): string {
  return `${fecha.getFullYear()}-${pad2(fecha.getMonth() + 1)}-${pad2(
    fecha.getDate(),
  )}T${pad2(fecha.getHours())}:${pad2(fecha.getMinutes())}`;
}

function formatearLegible(fecha: Date): string {
  const h24 = fecha.getHours();
  const periodo = h24 >= 12 ? "p. m." : "a. m.";
  const h12 = h24 % 12 === 0 ? 12 : h24 % 12;
  return `${pad2(fecha.getDate())} ${MESES_CORTOS_ES[fecha.getMonth()] ?? ""} ${fecha.getFullYear()} · ${pad2(h12)}:${pad2(fecha.getMinutes())} ${periodo}`;
}

function mismoDia(a: Date, b: Date): boolean {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}

function ajustarHoraDentroDeRango(
  fecha: Date,
  minDate?: Date,
  maxDate?: Date,
): Date {
  const ajustada = new Date(fecha.getTime());
  if (minDate && ajustada.getTime() < minDate.getTime()) {
    return new Date(
      minDate.getFullYear(),
      minDate.getMonth(),
      minDate.getDate(),
      minDate.getHours(),
      minDate.getMinutes(),
      0,
      0,
    );
  }
  if (maxDate && ajustada.getTime() > maxDate.getTime()) {
    return new Date(
      maxDate.getFullYear(),
      maxDate.getMonth(),
      maxDate.getDate(),
      maxDate.getHours(),
      maxDate.getMinutes(),
      0,
      0,
    );
  }
  return ajustada;
}

export function DateTimePicker({
  id,
  value,
  onChange,
  minDate,
  maxDate,
  placeholder = "Seleccionar fecha y hora",
  disabled = false,
}: DateTimePickerProps) {
  const contenedorRef = useRef<HTMLDivElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const [abierto, setAbierto] = useState(false);

  const fechaSeleccionada = useMemo(() => parsearValorLocal(value), [value]);

  const [mesVista, setMesVista] = useState<{ anio: number; mes: number }>(() => {
    const base = fechaSeleccionada ?? minDate ?? new Date();
    return { anio: base.getFullYear(), mes: base.getMonth() };
  });

  useEffect(() => {
    if (abierto) {
      const base = fechaSeleccionada ?? minDate ?? new Date();
      setMesVista({ anio: base.getFullYear(), mes: base.getMonth() });
      window.requestAnimationFrame(() => {
        panelRef.current?.scrollIntoView({ behavior: "smooth", block: "nearest" });
      });
    }
  }, [abierto, fechaSeleccionada, minDate]);

  useEffect(() => {
    if (!abierto) return;
    function manejarKey(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.stopPropagation();
        setAbierto(false);
      }
    }
    document.addEventListener("keydown", manejarKey);
    return () => document.removeEventListener("keydown", manejarKey);
  }, [abierto]);

  const minInicioDia = useMemo(() => (minDate ? inicioDelDia(minDate) : null), [minDate]);
  const maxFinDia = useMemo(() => (maxDate ? finDelDia(maxDate) : null), [maxDate]);

  const puedeIrMesAnterior = useMemo(() => {
    if (!minInicioDia) return true;
    const ultimoDiaMesAnterior = new Date(mesVista.anio, mesVista.mes, 0, 23, 59, 59, 999);
    return ultimoDiaMesAnterior.getTime() >= minInicioDia.getTime();
  }, [mesVista.anio, mesVista.mes, minInicioDia]);

  const puedeIrMesSiguiente = useMemo(() => {
    if (!maxFinDia) return true;
    const primerDiaMesSiguiente = new Date(mesVista.anio, mesVista.mes + 1, 1, 0, 0, 0, 0);
    return primerDiaMesSiguiente.getTime() <= maxFinDia.getTime();
  }, [mesVista.anio, mesVista.mes, maxFinDia]);

  const celdasCalendario = useMemo(() => {
    const primerDiaSemana = new Date(mesVista.anio, mesVista.mes, 1).getDay();
    const diasEnMes = new Date(mesVista.anio, mesVista.mes + 1, 0).getDate();
    const celdas: Array<{ fecha: Date; delMesActual: boolean; deshabilitado: boolean }> = [];

    for (let i = primerDiaSemana - 1; i >= 0; i -= 1) {
      const f = new Date(mesVista.anio, mesVista.mes, -i);
      const deshabilitado = Boolean(
        (minInicioDia && f.getTime() < minInicioDia.getTime()) ||
          (maxFinDia && f.getTime() > maxFinDia.getTime()),
      );
      celdas.push({ fecha: f, delMesActual: false, deshabilitado });
    }

    for (let dia = 1; dia <= diasEnMes; dia += 1) {
      const f = new Date(mesVista.anio, mesVista.mes, dia);
      const deshabilitado = Boolean(
        (minInicioDia && f.getTime() < minInicioDia.getTime()) ||
          (maxFinDia && f.getTime() > maxFinDia.getTime()),
      );
      celdas.push({ fecha: f, delMesActual: true, deshabilitado });
    }

    const resto = celdas.length % 7;
    if (resto !== 0) {
      const faltan = 7 - resto;
      for (let d = 1; d <= faltan; d += 1) {
        const f = new Date(mesVista.anio, mesVista.mes + 1, d);
        const deshabilitado = Boolean(
          (minInicioDia && f.getTime() < minInicioDia.getTime()) ||
            (maxFinDia && f.getTime() > maxFinDia.getTime()),
        );
        celdas.push({ fecha: f, delMesActual: false, deshabilitado });
      }
    }

    return celdas;
  }, [maxFinDia, mesVista.anio, mesVista.mes, minInicioDia]);

  const baseHora = fechaSeleccionada ?? minDate ?? new Date();
  const h24Actual = baseHora.getHours();
  const periodoActual: "AM" | "PM" = h24Actual >= 12 ? "PM" : "AM";
  const h12Actual = h24Actual % 12 === 0 ? 12 : h24Actual % 12;
  const minutoActual = baseHora.getMinutes();

  const opcionesMinutos = useMemo(() => {
    const set = new Set<number>(MINUTOS_BASE);
    set.add(minutoActual);
    return Array.from(set).sort((a, b) => a - b);
  }, [minutoActual]);

  const enDiaMaximo = Boolean(
    maxDate && fechaSeleccionada && mismoDia(fechaSeleccionada, maxDate),
  );
  const horaExcediaMaximo = useMemo(() => {
    if (!maxDate || !fechaSeleccionada) return false;
    return fechaSeleccionada.getTime() > maxDate.getTime();
  }, [fechaSeleccionada, maxDate]);

  function seleccionarDia(dia: Date) {
    const horaBase = fechaSeleccionada?.getHours() ?? 23;
    const minBase = fechaSeleccionada?.getMinutes() ?? 59;
    const candidato = new Date(
      dia.getFullYear(),
      dia.getMonth(),
      dia.getDate(),
      horaBase,
      minBase,
      0,
      0,
    );
    const ajustado = ajustarHoraDentroDeRango(candidato, minDate, maxDate);
    onChange(serializarValorLocal(ajustado));
  }

  function actualizarHora(nuevaHora12: number, nuevoMinuto: number, nuevoPeriodo: "AM" | "PM") {
    const base = fechaSeleccionada ?? minDate ?? new Date();
    let h24 = nuevaHora12 % 12;
    if (nuevoPeriodo === "PM") h24 += 12;
    const candidato = new Date(
      base.getFullYear(),
      base.getMonth(),
      base.getDate(),
      h24,
      nuevoMinuto,
      0,
      0,
    );
    const ajustado = ajustarHoraDentroDeRango(candidato, minDate, maxDate);
    onChange(serializarValorLocal(ajustado));
  }

  function moverMes(delta: number) {
    setMesVista((prev) => {
      const siguiente = new Date(prev.anio, prev.mes + delta, 1);
      return { anio: siguiente.getFullYear(), mes: siguiente.getMonth() };
    });
  }

  return (
    <div ref={contenedorRef} className="space-y-2">
      <button
        id={id}
        type="button"
        disabled={disabled}
        onClick={() => setAbierto((prev) => !prev)}
        aria-expanded={abierto}
        className={`flex h-11 w-full items-center justify-between gap-3 rounded-xl border bg-white px-3.5 text-left text-sm transition-all ${
          abierto
            ? "border-[#F97316] ring-2 ring-[#FED7AA]"
            : "border-[#E2E8F0] hover:border-[#CBD5E1]"
        } ${disabled ? "cursor-not-allowed opacity-60" : "cursor-pointer"}`}
      >
        <span className="flex items-center gap-2.5 min-w-0">
          <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
            <Calendar className="h-4 w-4" />
          </span>
          <span
            className={`truncate font-medium ${
              fechaSeleccionada ? "text-[#0F172A]" : "text-[#94A3B8]"
            }`}
          >
            {fechaSeleccionada ? formatearLegible(fechaSeleccionada) : placeholder}
          </span>
        </span>
        <ChevronDown
          className={`h-4 w-4 shrink-0 text-[#64748B] transition-transform duration-200 ${
            abierto ? "rotate-180 text-[#EA580C]" : ""
          }`}
        />
      </button>

      {abierto && (
        <div
          ref={panelRef}
          className="rounded-2xl border border-[#E2E8F0] bg-white p-4 shadow-xl"
        >
          {/* Navegación del mes */}
          <div className="mb-3 flex items-center justify-between gap-2">
            <button
              type="button"
              disabled={!puedeIrMesAnterior}
              onClick={() => moverMes(-1)}
              aria-label="Mes anterior"
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-35"
            >
              <ChevronLeft className="h-4 w-4" />
            </button>

            <span className="font-display text-sm font-semibold text-[#0F172A]">
              {MESES_ES[mesVista.mes]} {mesVista.anio}
            </span>

            <button
              type="button"
              disabled={!puedeIrMesSiguiente}
              onClick={() => moverMes(1)}
              aria-label="Mes siguiente"
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-35"
            >
              <ChevronRight className="h-4 w-4" />
            </button>
          </div>

          {/* Encabezados días de la semana */}
          <div className="mb-1 grid grid-cols-7 text-center text-[11px] font-semibold text-[#64748B]">
            {DIAS_SEMANA.map((dia) => (
              <div key={dia} className="py-1">
                {dia}
              </div>
            ))}
          </div>

          {/* Grilla de días */}
          <div className="grid grid-cols-7 gap-y-1 text-center">
            {celdasCalendario.map((celda) => {
              const seleccionado = Boolean(
                fechaSeleccionada && mismoDia(celda.fecha, fechaSeleccionada),
              );
              return (
                <button
                  key={`${celda.fecha.getFullYear()}-${celda.fecha.getMonth()}-${celda.fecha.getDate()}`}
                  type="button"
                  disabled={celda.deshabilitado}
                  onClick={() => seleccionarDia(celda.fecha)}
                  className={`mx-auto flex h-9 w-9 items-center justify-center rounded-full text-xs transition-colors ${
                    seleccionado
                      ? "bg-[#F97316] font-bold text-white shadow-sm"
                      : celda.deshabilitado
                        ? "cursor-not-allowed text-[#CBD5E1]"
                        : celda.delMesActual
                          ? "font-medium text-[#0F172A] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
                          : "font-normal text-[#94A3B8] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
                  }`}
                >
                  {pad2(celda.fecha.getDate())}
                </button>
              );
            })}
          </div>

          {/* Selector de hora tipo píldoras */}
          <div className="mt-4 border-t border-[#F1F5F9] pt-3.5">
            <div className="mb-2 flex items-center justify-between">
              <span className="inline-flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                <Clock className="h-3.5 w-3.5 text-[#F97316]" />
                Hora límite
              </span>
              {enDiaMaximo && maxDate && (
                <span className="text-[11px] font-medium text-[#EA580C]">
                  Máx. {pad2(maxDate.getHours() % 12 === 0 ? 12 : maxDate.getHours() % 12)}:
                  {pad2(maxDate.getMinutes())} {maxDate.getHours() >= 12 ? "p. m." : "a. m."}
                </span>
              )}
            </div>

            <div className="grid grid-cols-3 gap-2">
              <select
                aria-label="Hora"
                value={h12Actual}
                onChange={(e) => actualizarHora(Number(e.target.value), minutoActual, periodoActual)}
                className="h-9 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2 text-center text-xs font-semibold text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
              >
                {HORAS_12.map((h) => (
                  <option key={h} value={h}>
                    {pad2(h)}
                  </option>
                ))}
              </select>

              <select
                aria-label="Minutos"
                value={minutoActual}
                onChange={(e) => actualizarHora(h12Actual, Number(e.target.value), periodoActual)}
                className="h-9 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2 text-center text-xs font-semibold text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
              >
                {opcionesMinutos.map((m) => (
                  <option key={m} value={m}>
                    {pad2(m)}
                  </option>
                ))}
              </select>

              <select
                aria-label="Periodo AM o PM"
                value={periodoActual}
                onChange={(e) =>
                  actualizarHora(h12Actual, minutoActual, e.target.value as "AM" | "PM")
                }
                className="h-9 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2 text-center text-xs font-semibold text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
              >
                <option value="AM">AM</option>
                <option value="PM">PM</option>
              </select>
            </div>

            {horaExcediaMaximo && (
              <p className="mt-2 text-[11px] text-[#DC2626]">
                La hora seleccionada supera el tope máximo permitido.
              </p>
            )}
          </div>

          <div className="mt-3.5 flex justify-end">
            <button
              type="button"
              onClick={() => setAbierto(false)}
              className="rounded-lg bg-[#F97316] px-4 py-1.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
            >
              Listo
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
