"use client";

import { useState } from "react";
import { Lock } from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { formatearMonedaUsd } from "@/lib/api/ms-prg/formatters";
import { crearProgramaBeca } from "@/lib/api/ms-prg/programas.service";
import type { ModalidadCobertura, ProgramaBecaDetalleDto } from "@/lib/api/ms-prg/types";

export interface ProgramaPasoBaseProps {
  programa: ProgramaBecaDetalleDto | null;
  modoCreacion: boolean;
  onProgramaCreado: (creado: ProgramaBecaDetalleDto) => void;
}

const MODALIDADES: Array<{ value: ModalidadCobertura; label: string; desc: string }> = [
  {
    value: "TOTAL",
    label: "Cobertura Total",
    desc: "Cobertura integral (100%) de matrícula y aranceles.",
  },
  {
    value: "PARCIAL",
    label: "Cobertura Parcial",
    desc: "Porcentaje configurable sobre el costo de matrícula.",
  },
  {
    value: "MONTO_FIJO",
    label: "Monto Fijo",
    desc: "Estipendio fijo asignado por becario en cada período.",
  },
];

function etiquetaModalidad(programa: ProgramaBecaDetalleDto): string {
  const { modalidad, porcentajeCobertura, montoFijoPeriodo } = programa.politicaCobertura;
  if (modalidad === "PARCIAL") {
    return `Cobertura parcial (${porcentajeCobertura}%)`;
  }
  if (modalidad === "MONTO_FIJO") {
    return `Monto fijo (${formatearMonedaUsd(montoFijoPeriodo)} / becario)`;
  }
  return "Cobertura total (100%)";
}

export function ProgramaPasoBase({
  programa,
  modoCreacion,
  onProgramaCreado,
}: ProgramaPasoBaseProps) {
  const soloLectura = !modoCreacion && Boolean(programa);

  const [codigo, setCodigo] = useState("");
  const [nombre, setNombre] = useState("");
  const [descripcion, setDescripcion] = useState("");
  const [periodoInicialId, setPeriodoInicialId] = useState("2026-2");
  const [cupoTotal, setCupoTotal] = useState("20");
  const [duracionPeriodos, setDuracionPeriodos] = useState("8");
  const [vigenciaDesde, setVigenciaDesde] = useState("2026-08-01");
  const [vigenciaHasta, setVigenciaHasta] = useState("2030-07-31");
  const [modalidad, setModalidad] = useState<ModalidadCobertura>("TOTAL");
  const [porcentajeCobertura, setPorcentajeCobertura] = useState("75");
  const [montoFijoPeriodo, setMontoFijoPeriodo] = useState("1200");
  const [permiteAcumulacion, setPermiteAcumulacion] = useState(false);
  const [requiereCompromisoFirmado, setRequiereCompromisoFirmado] = useState(true);
  const [terminosCompromisoEspecial, setTerminosCompromisoEspecial] = useState("");
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  if (soloLectura && programa) {
    return (
      <div className="space-y-5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="font-display text-base font-bold text-[#0F172A]">
              Datos Base y Política de Cobertura
            </h3>
            <p className="text-xs text-[#64748B]">{programa.codigo} — {programa.nombre}</p>
          </div>
          <span className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1 text-[11px] font-medium text-[#64748B]">
            <Lock className="h-3.5 w-3.5" />
            Datos base de solo lectura
          </span>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4 text-xs">
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="text-[#64748B] block">Período Inicial</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A]">
              {programa.periodoInicialId}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="text-[#64748B] block">Cupo Total / Ocupados</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A] tabular-nums">
              {programa.cuposOcupados} / {programa.cupoTotal}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="text-[#64748B] block">Duración</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A]">
              {programa.duracionPeriodos} períodos
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="text-[#64748B] block">Modalidad Cobertura</span>
            <strong className="mt-0.5 block text-sm text-[#EA580C]">
              {etiquetaModalidad(programa)}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3 sm:col-span-2 lg:col-span-4">
            <span className="text-[#64748B] block">Descripción</span>
            <p className="mt-1 text-sm text-[#0F172A]">{programa.descripcion}</p>
          </div>
        </div>
      </div>
    );
  }

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setGuardando(true);

    try {
      const creado = await crearProgramaBeca({
        codigo: codigo.trim().toUpperCase(),
        nombre: nombre.trim(),
        descripcion: descripcion.trim(),
        politicaCobertura: {
          modalidad,
          porcentajeCobertura:
            modalidad === "TOTAL"
              ? 100
              : modalidad === "PARCIAL"
                ? Number.parseFloat(porcentajeCobertura) || 0
                : 0,
          montoFijoPeriodo:
            modalidad === "MONTO_FIJO" ? Number.parseFloat(montoFijoPeriodo) || 0 : 0,
          moneda: "USD",
        },
        cupoTotal: Number.parseInt(cupoTotal, 10) || 1,
        duracionPeriodos: Number.parseInt(duracionPeriodos, 10) || 1,
        periodoInicialId: periodoInicialId.trim(),
        vigenciaDesde,
        vigenciaHasta,
        permiteAcumulacion,
        requiereCompromisoFirmado,
        terminosCompromisoEspecial: terminosCompromisoEspecial.trim() || null,
      });

      onProgramaCreado(creado);
    } catch (err) {
      setError(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <PermissionGate
      permission="programas:crear"
      fallback={
        <div className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-xs text-[#92400E]">
          Tu perfil no cuenta con permiso para crear nuevos programas de becas.
        </div>
      }
    >
      <form
        onSubmit={manejarSubmit}
        className="space-y-5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5"
      >
        <div>
          <h3 className="font-display text-base font-bold text-[#0F172A]">
            Paso 1 — Crear Programa y Política de Cobertura
          </h3>
          <p className="text-xs text-[#64748B]">
            El programa se crea en estado BORRADOR y habilita la asignación de fondos y reglas de
            elegibilidad.
          </p>
        </div>

        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Código *</label>
            <input
              type="text"
              required
              value={codigo}
              onChange={(e) => setCodigo(e.target.value)}
              placeholder="PRG-STEM-2026"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm uppercase focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div className="lg:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Nombre *</label>
            <input
              type="text"
              required
              value={nombre}
              onChange={(e) => setNombre(e.target.value)}
              placeholder="Beca Excelencia Ingeniería"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Período Inicial *
            </label>
            <input
              type="text"
              required
              value={periodoInicialId}
              onChange={(e) => setPeriodoInicialId(e.target.value)}
              placeholder="2026-2"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Cupo Total *
            </label>
            <input
              type="number"
              min="1"
              required
              value={cupoTotal}
              onChange={(e) => setCupoTotal(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Duración (períodos) *
            </label>
            <input
              type="number"
              min="1"
              required
              value={duracionPeriodos}
              onChange={(e) => setDuracionPeriodos(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm tabular-nums focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Vigencia Desde *
            </label>
            <input
              type="date"
              required
              value={vigenciaDesde}
              onChange={(e) => setVigenciaDesde(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Vigencia Hasta *
            </label>
            <input
              type="date"
              required
              value={vigenciaHasta}
              onChange={(e) => setVigenciaHasta(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div className="sm:col-span-2 lg:col-span-4">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Descripción *
            </label>
            <textarea
              rows={2}
              required
              value={descripcion}
              onChange={(e) => setDescripcion(e.target.value)}
              placeholder="Alcance académico, beneficiarios y objetivos del programa..."
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div className="space-y-2">
          <p className="text-xs font-semibold text-[#0F172A]">Modalidad de Cobertura (USD)</p>
          <div className="grid grid-cols-1 gap-3 md:grid-cols-3">
            {MODALIDADES.map((m) => {
              const sel = modalidad === m.value;
              return (
                <div
                  key={m.value}
                  onClick={() => setModalidad(m.value)}
                  className={`cursor-pointer rounded-xl border p-4 transition-all ${
                    sel
                      ? "border-[#FED7AA] bg-[#FFF7ED] shadow-xs"
                      : "border-[#E2E8F0] bg-white hover:border-[#FDBA74]"
                  }`}
                >
                  <div className="flex items-center justify-between">
                    <span className="font-display text-sm font-bold text-[#0F172A]">
                      {m.label}
                    </span>
                    <input
                      type="radio"
                      name="modalidad"
                      checked={sel}
                      onChange={() => setModalidad(m.value)}
                      className="accent-[#F97316]"
                    />
                  </div>
                  <p className="mt-1 text-xs text-[#64748B]">{m.desc}</p>
                  {m.value === "PARCIAL" && (
                    <input
                      type="number"
                      min="1"
                      max="99"
                      step="0.01"
                      disabled={!sel}
                      value={porcentajeCobertura}
                      onClick={(e) => e.stopPropagation()}
                      onChange={(e) => setPorcentajeCobertura(e.target.value)}
                      className="mt-2 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs tabular-nums disabled:bg-[#F1F5F9]"
                      placeholder="Porcentaje %"
                    />
                  )}
                  {m.value === "MONTO_FIJO" && (
                    <input
                      type="number"
                      min="1"
                      step="0.01"
                      disabled={!sel}
                      value={montoFijoPeriodo}
                      onClick={(e) => e.stopPropagation()}
                      onChange={(e) => setMontoFijoPeriodo(e.target.value)}
                      className="mt-2 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs tabular-nums disabled:bg-[#F1F5F9]"
                      placeholder="USD por período"
                    />
                  )}
                </div>
              );
            })}
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 rounded-xl border border-[#E2E8F0] bg-white p-4 md:grid-cols-2">
          <div className="space-y-3">
            <label className="flex cursor-pointer items-center justify-between gap-3 text-xs">
              <span>
                <strong className="block text-[#0F172A]">Permite Acumulación</strong>
                <span className="text-[#64748B]">Compatible con otras becas externas</span>
              </span>
              <input
                type="checkbox"
                checked={permiteAcumulacion}
                onChange={(e) => setPermiteAcumulacion(e.target.checked)}
                className="h-4 w-4 accent-[#F97316]"
              />
            </label>
            <label className="flex cursor-pointer items-center justify-between gap-3 text-xs">
              <span>
                <strong className="block text-[#0F172A]">Requiere Compromiso Firmado</strong>
                <span className="text-[#64748B]">Exige carta de compromiso del becario</span>
              </span>
              <input
                type="checkbox"
                checked={requiereCompromisoFirmado}
                onChange={(e) => setRequiereCompromisoFirmado(e.target.checked)}
                className="h-4 w-4 accent-[#F97316]"
              />
            </label>
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Términos de Compromiso Especial (opcional)
            </label>
            <textarea
              rows={3}
              value={terminosCompromisoEspecial}
              onChange={(e) => setTerminosCompromisoEspecial(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs focus:border-[#F97316] focus:bg-white focus:outline-none"
            />
          </div>
        </div>

        <div className="flex justify-end">
          <button
            type="submit"
            disabled={guardando}
            className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
          >
            {guardando ? "Creando programa..." : "Crear programa (BORRADOR)"}
          </button>
        </div>
      </form>
    </PermissionGate>
  );
}
