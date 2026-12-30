"use client";

import { useMemo, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { AlertTriangle, Lock, X } from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { ApiProblemError } from "@/lib/api/problem-details";
import { formatearMonedaUsd } from "@/lib/api/ms-prg/formatters";
import { crearProgramaBeca } from "@/lib/api/ms-prg/programas.service";
import type { ModalidadCobertura, ProgramaBecaDetalleDto } from "@/lib/api/ms-prg/types";
import {
  sanitizarMontoDecimal,
  validarPeriodoAcademico,
} from "@/lib/validation/donantes-form";

export interface ProgramaPasoBaseProps {
  programa: ProgramaBecaDetalleDto | null;
  modoCreacion: boolean;
  onProgramaCreado: (creado: ProgramaBecaDetalleDto) => void;
}

type CampoProgramaBase =
  | "codigo"
  | "nombre"
  | "periodoInicialId"
  | "cupoTotal"
  | "duracionPeriodos"
  | "vigenciaDesde"
  | "vigenciaHasta"
  | "descripcion"
  | "porcentajeCobertura"
  | "montoFijoPeriodo";

const TODOS_CAMPOS: Record<CampoProgramaBase, boolean> = {
  codigo: true,
  nombre: true,
  periodoInicialId: true,
  cupoTotal: true,
  duracionPeriodos: true,
  vigenciaDesde: true,
  vigenciaHasta: true,
  descripcion: true,
  porcentajeCobertura: true,
  montoFijoPeriodo: true,
};

const CODIGO_PROGRAMA_REGEX = /^[A-Z0-9-]{3,30}$/;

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
    desc: "Estipendio fijo en USD asignado por becario en cada período.",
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

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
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
  const periodos = usePeriodosPrograma([programa?.periodoInicialId]);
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
  const [tocados, setTocados] = useState<Partial<Record<CampoProgramaBase, boolean>>>({});
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const erroresCampos = useMemo<Record<CampoProgramaBase, string | null>>(() => {
    const codLimpio = codigo.trim().toUpperCase();
    const cupoNum = Number.parseInt(cupoTotal, 10);
    const durNum = Number.parseInt(duracionPeriodos, 10);
    const pctNum = Number.parseFloat(porcentajeCobertura);
    const fijoNum = Number.parseFloat(montoFijoPeriodo);

    return {
      codigo: !codLimpio
        ? "El código del programa es obligatorio."
        : !CODIGO_PROGRAMA_REGEX.test(codLimpio)
          ? "Solo letras, números y guiones (3 a 30 caracteres, ej. PRG-STEM-2026)."
          : null,
      nombre:
        nombre.trim().length < 3 ? "El nombre debe tener al menos 3 caracteres." : null,
      periodoInicialId: validarPeriodoAcademico(periodoInicialId),
      cupoTotal:
        !cupoTotal.trim() || !Number.isInteger(cupoNum) || cupoNum < 1
          ? "El cupo total debe ser un número entero mayor o igual a 1."
          : null,
      duracionPeriodos:
        !duracionPeriodos.trim() || !Number.isInteger(durNum) || durNum < 1
          ? "La duración debe ser un número entero mayor o igual a 1."
          : null,
      vigenciaDesde: !vigenciaDesde.trim() ? "La fecha de inicio es obligatoria." : null,
      vigenciaHasta: !vigenciaHasta.trim()
        ? "La fecha de fin es obligatoria."
        : vigenciaDesde && vigenciaHasta <= vigenciaDesde
          ? "La fecha de fin de vigencia debe ser posterior a la fecha de inicio."
          : null,
      descripcion:
        descripcion.trim().length < 5
          ? "Ingresa una descripción más completa (mínimo 5 caracteres)."
          : null,
      porcentajeCobertura:
        modalidad !== "PARCIAL"
          ? null
          : !porcentajeCobertura.trim() ||
              !Number.isFinite(pctNum) ||
              pctNum <= 0 ||
              pctNum >= 100
            ? "Ingresa un porcentaje mayor a 0% y menor a 100%."
            : null,
      montoFijoPeriodo:
        modalidad !== "MONTO_FIJO"
          ? null
          : !montoFijoPeriodo.trim() || !Number.isFinite(fijoNum) || fijoNum <= 0
            ? "Ingresa un monto fijo en USD mayor a 0.00."
            : null,
    };
  }, [
    codigo,
    nombre,
    periodoInicialId,
    cupoTotal,
    duracionPeriodos,
    vigenciaDesde,
    vigenciaHasta,
    descripcion,
    modalidad,
    porcentajeCobertura,
    montoFijoPeriodo,
  ]);

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoProgramaBase) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
    if (error) {
      setError(null);
    }
  }

  function errorVisible(campo: CampoProgramaBase): string | null {
    if (
      campo === "codigo" &&
      error instanceof ApiProblemError &&
      error.codigo === "CODIGO_PROGRAMA_DUPLICADO"
    ) {
      return textoVisible(error.detail ?? error.message, "El valor indicado ya está registrado.");
    }
    return tocados[campo] ? erroresCampos[campo] : null;
  }

  const mensajeErrorServidor = useMemo(() => {
    if (!error) return null;
    if (error instanceof ApiProblemError) {
      const detalle = error.detail ?? error.message;
      return detalle.replace(/\s*\(RN-[A-Z]{2,5}-\d{1,3}\)/gi, "");
    }
    return error instanceof Error ? error.message : "No se pudo completar la operación.";
  }, [error]);

  if (soloLectura && programa) {
    return (
      <div className="space-y-5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="font-display text-base font-bold text-[#0F172A]">
              Datos Base y Política de Cobertura
            </h3>
            <p className="text-xs text-[#64748B]">
              {programa.codigo} — {programa.nombre}
            </p>
          </div>
          <span className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1 text-[11px] font-medium text-[#64748B]">
            <Lock className="h-3.5 w-3.5" />
            Datos base de solo lectura
          </span>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4 text-xs">
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="block text-[#64748B]">Período Inicial</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A]">
              {nombrePeriodo(periodos, programa.periodoInicialId)}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="block text-[#64748B]">Cupo Total / Ocupados</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A] tabular-nums">
              {programa.cuposOcupados} / {programa.cupoTotal}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="block text-[#64748B]">Duración</span>
            <strong className="mt-0.5 block text-sm text-[#0F172A]">
              {programa.duracionPeriodos} períodos
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
            <span className="block text-[#64748B]">Modalidad Cobertura</span>
            <strong className="mt-0.5 block text-sm text-[#EA580C]">
              {etiquetaModalidad(programa)}
            </strong>
          </div>
          <div className="rounded-lg border border-[#E2E8F0] bg-white p-3 sm:col-span-2 lg:col-span-4">
            <span className="block text-[#64748B]">Descripción</span>
            <p className="mt-1 text-sm text-[#0F172A]">{textoVisible(programa.descripcion, "Sin descripción")}</p>
          </div>
        </div>
      </div>
    );
  }

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setTocados(TODOS_CAMPOS);

    if (!formularioValido) {
      return;
    }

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
        noValidate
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

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Código *</label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("codigo"))}
              value={codigo}
              onChange={(e) => {
                setCodigo(e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase());
                marcarTocado("codigo");
              }}
              onBlur={() => marcarTocado("codigo")}
              placeholder="PRG-STEM-2026"
              className={claseInput(
                Boolean(errorVisible("codigo")),
                "h-10 w-full rounded-lg border bg-white px-3 font-mono text-sm uppercase focus:outline-none",
              )}
            />
            {errorVisible("codigo") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("codigo")}
              </p>
            )}
          </div>
          <div className="lg:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Nombre *</label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("nombre"))}
              value={nombre}
              onChange={(e) => {
                setNombre(e.target.value);
                marcarTocado("nombre");
              }}
              onBlur={() => marcarTocado("nombre")}
              placeholder="Beca Excelencia Ingeniería"
              className={claseInput(
                Boolean(errorVisible("nombre")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("nombre") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("nombre")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Período Inicial *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("periodoInicialId"))}
              value={periodoInicialId}
              onChange={(e) => {
                setPeriodoInicialId(e.target.value.replace(/\s+/g, ""));
                marcarTocado("periodoInicialId");
              }}
              onBlur={() => marcarTocado("periodoInicialId")}
              placeholder="2026-2"
              className={claseInput(
                Boolean(errorVisible("periodoInicialId")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("periodoInicialId") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("periodoInicialId")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Cupo Total *
            </label>
            <input
              type="text"
              inputMode="numeric"
              required
              aria-invalid={Boolean(errorVisible("cupoTotal"))}
              value={cupoTotal}
              onChange={(e) => {
                setCupoTotal(e.target.value.replace(/\D/g, "").slice(0, 5));
                marcarTocado("cupoTotal");
              }}
              onBlur={() => marcarTocado("cupoTotal")}
              placeholder="20"
              className={claseInput(
                Boolean(errorVisible("cupoTotal")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm tabular-nums focus:outline-none",
              )}
            />
            {errorVisible("cupoTotal") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("cupoTotal")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Duración (períodos) *
            </label>
            <input
              type="text"
              inputMode="numeric"
              required
              aria-invalid={Boolean(errorVisible("duracionPeriodos"))}
              value={duracionPeriodos}
              onChange={(e) => {
                setDuracionPeriodos(e.target.value.replace(/\D/g, "").slice(0, 2));
                marcarTocado("duracionPeriodos");
              }}
              onBlur={() => marcarTocado("duracionPeriodos")}
              placeholder="8"
              className={claseInput(
                Boolean(errorVisible("duracionPeriodos")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm tabular-nums focus:outline-none",
              )}
            />
            {errorVisible("duracionPeriodos") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("duracionPeriodos")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Vigencia Desde *
            </label>
            <input
              type="date"
              required
              aria-invalid={Boolean(errorVisible("vigenciaDesde"))}
              value={vigenciaDesde}
              onChange={(e) => {
                setVigenciaDesde(e.target.value);
                marcarTocado("vigenciaDesde");
              }}
              onBlur={() => marcarTocado("vigenciaDesde")}
              className={claseInput(
                Boolean(errorVisible("vigenciaDesde")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("vigenciaDesde") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("vigenciaDesde")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Vigencia Hasta *
            </label>
            <input
              type="date"
              required
              min={vigenciaDesde || undefined}
              aria-invalid={Boolean(errorVisible("vigenciaHasta"))}
              value={vigenciaHasta}
              onChange={(e) => {
                setVigenciaHasta(e.target.value);
                marcarTocado("vigenciaHasta");
              }}
              onBlur={() => marcarTocado("vigenciaHasta")}
              className={claseInput(
                Boolean(errorVisible("vigenciaHasta")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("vigenciaHasta") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("vigenciaHasta")}
              </p>
            )}
          </div>
          <div className="sm:col-span-2 lg:col-span-4">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Descripción *
            </label>
            <textarea
              rows={2}
              required
              aria-invalid={Boolean(errorVisible("descripcion"))}
              value={descripcion}
              onChange={(e) => {
                setDescripcion(e.target.value);
                marcarTocado("descripcion");
              }}
              onBlur={() => marcarTocado("descripcion")}
              placeholder="Alcance académico, beneficiarios y objetivos del programa..."
              className={claseInput(
                Boolean(errorVisible("descripcion")),
                "w-full rounded-lg border bg-white px-3 py-2 text-sm focus:outline-none",
              )}
            />
            {errorVisible("descripcion") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("descripcion")}
              </p>
            )}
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
                  onClick={() => {
                    setModalidad(m.value);
                    if (error) setError(null);
                  }}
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
                      onChange={() => {
                        setModalidad(m.value);
                        if (error) setError(null);
                      }}
                      className="accent-[#F97316]"
                    />
                  </div>
                  <p className="mt-1 text-xs text-[#64748B]">{m.desc}</p>
                  {m.value === "PARCIAL" && (
                    <div className="mt-2" onClick={(e) => e.stopPropagation()}>
                      <div
                        className={`flex overflow-hidden rounded-lg border ${
                          sel && errorVisible("porcentajeCobertura")
                            ? "border-[#EF4444]"
                            : "border-[#E2E8F0] focus-within:border-[#F97316]"
                        }`}
                      >
                        <input
                          type="text"
                          inputMode="decimal"
                          disabled={!sel}
                          aria-invalid={Boolean(sel && errorVisible("porcentajeCobertura"))}
                          value={porcentajeCobertura}
                          onChange={(e) => {
                            setPorcentajeCobertura(sanitizarMontoDecimal(e.target.value));
                            marcarTocado("porcentajeCobertura");
                          }}
                          onBlur={() => marcarTocado("porcentajeCobertura")}
                          className="h-9 flex-1 bg-white px-2.5 text-xs tabular-nums focus:outline-none disabled:bg-[#F1F5F9]"
                          placeholder="75"
                        />
                        <span className="inline-flex items-center bg-[#F1F5F9] px-2.5 text-xs font-semibold text-[#475569]">
                          %
                        </span>
                      </div>
                      {sel && errorVisible("porcentajeCobertura") && (
                        <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                          {errorVisible("porcentajeCobertura")}
                        </p>
                      )}
                    </div>
                  )}
                  {m.value === "MONTO_FIJO" && (
                    <div className="mt-2" onClick={(e) => e.stopPropagation()}>
                      <div
                        className={`flex overflow-hidden rounded-lg border ${
                          sel && errorVisible("montoFijoPeriodo")
                            ? "border-[#EF4444]"
                            : "border-[#E2E8F0] focus-within:border-[#F97316]"
                        }`}
                      >
                        <span className="inline-flex items-center bg-[#F1F5F9] px-2.5 text-xs font-semibold text-[#0F172A]">
                          $
                        </span>
                        <input
                          type="text"
                          inputMode="decimal"
                          disabled={!sel}
                          aria-invalid={Boolean(sel && errorVisible("montoFijoPeriodo"))}
                          value={montoFijoPeriodo}
                          onChange={(e) => {
                            setMontoFijoPeriodo(sanitizarMontoDecimal(e.target.value));
                            marcarTocado("montoFijoPeriodo");
                          }}
                          onBlur={() => marcarTocado("montoFijoPeriodo")}
                          className="h-9 flex-1 bg-white px-2.5 text-xs tabular-nums focus:outline-none disabled:bg-[#F1F5F9]"
                          placeholder="1200.00"
                        />
                        <span className="inline-flex items-center bg-[#F1F5F9] px-2.5 text-[11px] font-semibold text-[#475569]">
                          USD / período
                        </span>
                      </div>
                      {sel && errorVisible("montoFijoPeriodo") && (
                        <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                          {errorVisible("montoFijoPeriodo")}
                        </p>
                      )}
                    </div>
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

        <div className="flex flex-wrap items-center justify-end gap-3">
          {mensajeErrorServidor && (
            <div
              role="alert"
              className="mr-auto flex min-w-0 flex-1 items-center gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 text-[#DC2626]" />
              <span className="min-w-0 flex-1 leading-snug">
                {textoVisible(mensajeErrorServidor, "No se pudo completar la operación.")}
              </span>
              <button
                type="button"
                onClick={() => setError(null)}
                className="shrink-0 rounded p-0.5 text-[#991B1B]/70 hover:text-[#991B1B]"
                aria-label="Ocultar error"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          <button
            type="submit"
            disabled={guardando}
            className="h-10 shrink-0 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
          >
            {guardando ? "Creando programa..." : "Crear programa (BORRADOR)"}
          </button>
        </div>
      </form>
    </PermissionGate>
  );
}
