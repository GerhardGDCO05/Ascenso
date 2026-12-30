"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import { Check, CheckCircle2, GraduationCap, Plus, Search } from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { ProgramaPasoBase } from "@/components/programas/programa-paso-base";
import { ProgramaPasoElegibilidad } from "@/components/programas/programa-paso-elegibilidad";
import { ProgramaPasoFondos } from "@/components/programas/programa-paso-fondos";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { consultarDonantes } from "@/lib/api/ms-prg/donantes.service";
import { formatearFecha, formatearMonedaUsd } from "@/lib/api/ms-prg/formatters";
import {
  consultarProgramas,
  obtenerProgramaPorId,
} from "@/lib/api/ms-prg/programas.service";
import type {
  DonanteResumenDto,
  ProgramaBecaDetalleDto,
  ProgramaBecaResumenDto,
  UniversidadDetalleDto,
} from "@/lib/api/ms-prg/types";
import {
  consultarUniversidades,
  obtenerUniversidadPorId,
} from "@/lib/api/ms-prg/universidades.service";

const TAMANO_PAGINA = 10;

const ESTADOS = ["", "BORRADOR", "CONFIGURADO", "ACTIVO", "CERRADO", "ARCHIVADO"] as const;

function badgeEstadoPrograma(estado: string): BadgeVariant {
  switch (estado) {
    case "ACTIVO":
      return "success";
    case "CONFIGURADO":
      return "primary";
    case "CERRADO":
      return "dark";
    case "ARCHIVADO":
      return "neutral";
    default:
      return "warning";
  }
}

export function ProgramasView() {
  const [lista, setLista] = useState<ProgramaBecaResumenDto[]>([]);
  const periodos = usePeriodosPrograma(lista.map((p) => p.periodoInicialId));
  const [pagina, setPagina] = useState(1);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [estadoFiltro, setEstadoFiltro] = useState("");
  const [modalidadFiltro, setModalidadFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [seleccionadoId, setSeleccionadoId] = useState<string | null>(null);
  const [detalle, setDetalle] = useState<ProgramaBecaDetalleDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const [modoCreacion, setModoCreacion] = useState(false);
  const [pasoActivo, setPasoActivo] = useState<1 | 2 | 3>(1);
  const [donantes, setDonantes] = useState<DonanteResumenDto[]>([]);
  const [universidades, setUniversidades] = useState<UniversidadDetalleDto[]>([]);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarProgramas = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const resp = await consultarProgramas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        estado: estadoFiltro || undefined,
        modalidadCobertura: modalidadFiltro || undefined,
        periodoInicialId: periodoFiltro.trim() || undefined,
        busqueda: busqueda.trim() || undefined,
      });
      setLista(resp.items);
      setTotalRegistros(resp.totalRegistros);
      setSeleccionadoId((prev) => {
        if (modoCreacion) return prev;
        if (prev && resp.items.some((p) => p.id === prev)) return prev;
        return resp.items[0]?.id ?? null;
      });
    } catch (err) {
      setErrorLista(err);
    } finally {
      setCargandoLista(false);
    }
  }, [pagina, estadoFiltro, modalidadFiltro, periodoFiltro, busqueda, modoCreacion]);

  const cargarCatalogosAuxiliares = useCallback(async () => {
    try {
      const [donantesResp, univResp] = await Promise.all([
        consultarDonantes({ pagina: 1, tamanoPagina: 100 }),
        consultarUniversidades({ pagina: 1, tamanoPagina: 50 }),
      ]);
      setDonantes(donantesResp.items);

      const detallesUniv = await Promise.allSettled(
        univResp.items.map((u) => obtenerUniversidadPorId(u.id)),
      );
      setUniversidades(
        detallesUniv
          .filter((r): r is PromiseFulfilledResult<UniversidadDetalleDto> => r.status === "fulfilled")
          .map((r) => r.value),
      );
    } catch {
      // Fallback silencioso: los pasos permiten operar y muestran una referencia legible si falla el cruce.
    }
  }, []);

  useEffect(() => {
    void cargarProgramas();
  }, [cargarProgramas]);

  useEffect(() => {
    void cargarCatalogosAuxiliares();
  }, [cargarCatalogosAuxiliares]);

  useEffect(() => {
    if (modoCreacion || !seleccionadoId) {
      if (modoCreacion) setDetalle(null);
      return;
    }

    let cancelado = false;
    setCargandoDetalle(true);
    setErrorDetalle(null);
    obtenerProgramaPorId(seleccionadoId)
      .then((data) => {
        if (!cancelado) setDetalle(data);
      })
      .catch((err) => {
        if (!cancelado) {
          setErrorDetalle(err);
          setDetalle(null);
        }
      })
      .finally(() => {
        if (!cancelado) setCargandoDetalle(false);
      });

    return () => {
      cancelado = true;
    };
  }, [seleccionadoId, modoCreacion]);

  const wizardRef = useRef<HTMLElement | null>(null);

  function iniciarCreacion() {
    setMensajeExito(null);
    setModoCreacion(true);
    setSeleccionadoId(null);
    setDetalle(null);
    setPasoActivo(1);
    requestAnimationFrame(() => {
      wizardRef.current?.scrollIntoView({ behavior: "smooth", block: "start" });
    });
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Programas de Becas</Badge>
            <span className="text-xs text-[#64748B]">Catálogo y configuración</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Catálogo y Configuración de Programas de Becas
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Política de cobertura, asignación de fondos desde donantes y criterios de elegibilidad y
            permanencia.
          </p>
        </div>

        <PermissionGate
          permission="programas:crear"
          fallback={
            <span className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3 py-2 text-xs text-[#92400E]">
              Sin permiso para crear programas
            </span>
          }
        >
          <button
            type="button"
            onClick={iniciarCreacion}
            className="inline-flex h-10 shrink-0 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs hover:bg-[#EA580C]"
          >
            <Plus className="h-4 w-4" />
            <span>Crear programa</span>
          </button>
        </PermissionGate>
      </div>

      {mensajeExito && (
        <div className="flex items-center justify-between gap-2 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-2.5 text-xs font-medium text-[#166534]">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            {mensajeExito}
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="font-semibold underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="space-y-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <div className="flex flex-wrap gap-1.5">
            {ESTADOS.map((st) => (
              <button
                key={st || "ALL"}
                type="button"
                onClick={() => {
                  setPagina(1);
                  setEstadoFiltro(st);
                }}
                className={`rounded-full border px-3 py-1 text-xs font-semibold transition-colors ${
                  estadoFiltro === st
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                    : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9]"
                }`}
              >
                {st || "Todos"}
              </button>
            ))}
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <div className="relative min-w-[220px] flex-1 max-w-sm">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="programas-busqueda"
                name="programas-busqueda"
                type="text"
                aria-label="Buscar programa por código o nombre"
                value={busqueda}
                onChange={(e) => {
                  setPagina(1);
                  setBusqueda(e.target.value);
                }}
                placeholder="Buscar código o nombre..."
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-xs focus:border-[#F97316] focus:outline-none"
              />
            </div>

            <select
              id="programas-filtro-modalidad"
              name="programas-filtro-modalidad"
              value={modalidadFiltro}
              onChange={(e) => {
                setPagina(1);
                setModalidadFiltro(e.target.value);
              }}
              aria-label="Filtrar modalidad de cobertura"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs focus:border-[#F97316] focus:outline-none"
            >
              <option value="">Modalidad: Todas</option>
              <option value="TOTAL">Cobertura total</option>
              <option value="PARCIAL">Cobertura parcial</option>
              <option value="MONTO_FIJO">Monto fijo</option>
            </select>

            <input
              id="programas-filtro-periodo"
              name="programas-filtro-periodo"
              type="text"
              aria-label="Filtrar programas por período académico"
              value={periodoFiltro}
              onChange={(e) => {
                setPagina(1);
                setPeriodoFiltro(e.target.value);
              }}
              placeholder="Período (ej. 2026-2)"
              className="h-9 w-40 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <ProblemAlert error={errorLista} className="m-4" />

        {cargandoLista ? (
          <div className="space-y-2 p-6">
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
          </div>
        ) : lista.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<GraduationCap className="h-5 w-5" />}
              title="No hay programas registrados"
              description="Crea el primer programa de becas o ajusta los filtros."
            />
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Código</th>
                    <th className="px-4 py-3">Programa</th>
                    <th className="px-4 py-3">Modalidad</th>
                    <th className="px-4 py-3 whitespace-nowrap">Cupos</th>
                    <th className="px-4 py-3 whitespace-nowrap">Período</th>
                    <th className="px-4 py-3 text-right whitespace-nowrap">Presupuesto</th>
                    <th className="px-4 py-3 whitespace-nowrap">Vigencia</th>
                    <th className="px-4 py-3 text-center">Estado</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {lista.map((p) => {
                    const activo = !modoCreacion && seleccionadoId === p.id;
                    return (
                      <tr
                        key={p.id}
                        onClick={() => {
                          setModoCreacion(false);
                          setSeleccionadoId(p.id);
                        }}
                        className={`cursor-pointer transition-colors ${
                          activo ? "bg-[#FFF7ED]" : "hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <td className="px-4 py-3 font-mono text-xs font-bold text-[#0F172A] whitespace-nowrap">
                          {p.codigo}
                        </td>
                        <td className="px-4 py-3 font-medium text-[#0F172A]">{p.nombre}</td>
                        <td className="px-4 py-3">
                          <Badge variant="neutral">
                            {p.modalidadCobertura === "TOTAL"
                              ? "Cobertura total"
                              : p.modalidadCobertura === "PARCIAL"
                                ? "Cobertura parcial"
                                : p.modalidadCobertura === "MONTO_FIJO"
                                  ? "Monto fijo"
                                  : p.modalidadCobertura}
                          </Badge>
                        </td>
                        <td className="px-4 py-3 text-xs tabular-nums whitespace-nowrap">
                          {p.cuposOcupados} / {p.cupoTotal}
                        </td>
                        <td className="px-4 py-3 text-xs text-[#475569]">{nombrePeriodo(periodos, p.periodoInicialId)}</td>
                        <td className="px-4 py-3 text-right font-semibold tabular-nums whitespace-nowrap">
                          {formatearMonedaUsd(p.presupuestoTotalAsignado)}
                        </td>
                        <td className="px-4 py-3 text-xs text-[#64748B] whitespace-nowrap">
                          {formatearFecha(p.vigenciaDesde)} – {formatearFecha(p.vigenciaHasta)}
                        </td>
                        <td className="px-4 py-3 text-center">
                          <Badge variant={badgeEstadoPrograma(p.estado)} dot>
                            {p.estado}
                          </Badge>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            <Pagination
              pagina={pagina}
              tamanoPagina={TAMANO_PAGINA}
              totalRegistros={totalRegistros}
              onChangePagina={setPagina}
              etiquetaEntidad="programas"
            />
          </>
        )}
      </section>

      <section
        ref={wizardRef}
        className="scroll-mt-6 space-y-5 rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs"
      >
        <div className="flex flex-col gap-3 rounded-xl bg-[#F8FAFC] p-3 md:flex-row md:items-center md:justify-between">
          {[
            { num: 1 as const, label: "Datos Base y Cobertura" },
            { num: 2 as const, label: "Fondos y Donantes" },
            { num: 3 as const, label: "Elegibilidad y Permanencia" },
          ].map((step, idx) => {
            const esMontoFijo = detalle?.politicaCobertura.modalidad === "MONTO_FIJO";
            const objetivoFijo =
              detalle && esMontoFijo
                ? Number((detalle.cupoTotal * detalle.politicaCobertura.montoFijoPeriodo).toFixed(2))
                : null;
            const paso2Completo = Boolean(
              detalle &&
                (objetivoFijo !== null
                  ? Math.abs(detalle.presupuestoTotalAsignado - objetivoFijo) < 0.01
                  : detalle.presupuestoTotalAsignado > 0),
            );
            const habilitado =
              step.num === 1 ||
              (step.num === 2 && Boolean(detalle)) ||
              (step.num === 3 && paso2Completo);
            const activo = pasoActivo === step.num;
            const completado =
              (step.num === 1 && Boolean(detalle)) ||
              (step.num === 2 && paso2Completo) ||
              (step.num === 3 && Boolean(detalle?.criteriosElegibilidad));
            return (
              <div key={step.num} className="flex flex-1 items-center gap-3">
                <button
                  type="button"
                  disabled={!habilitado}
                  onClick={() => setPasoActivo(step.num)}
                  className={`flex items-center gap-2.5 text-left transition-opacity disabled:cursor-not-allowed disabled:opacity-45 ${
                    activo ? "opacity-100" : "opacity-80 hover:opacity-100"
                  }`}
                >
                  <span
                    className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-xs font-bold ${
                      activo
                        ? "bg-[#F97316] text-white"
                        : completado
                          ? "bg-[#DCFCE7] text-[#166534]"
                          : "bg-[#E2E8F0] text-[#475569]"
                    }`}
                  >
                    {completado && !activo ? <Check className="h-4 w-4" /> : step.num}
                  </span>
                  <span className="flex flex-col">
                    <span className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Paso {step.num}
                    </span>
                    <span className="text-xs font-semibold text-[#0F172A]">{step.label}</span>
                  </span>
                </button>
                {idx < 2 && <div className="hidden h-px flex-1 bg-[#E2E8F0] md:block" />}
              </div>
            );
          })}
        </div>

        <ProblemAlert error={errorDetalle} />

        {cargandoDetalle ? (
          <Skeleton className="h-48 w-full" />
        ) : pasoActivo === 1 ? (
          <ProgramaPasoBase
            programa={detalle}
            modoCreacion={modoCreacion}
            onProgramaCreado={(creado) => {
              setModoCreacion(false);
              setSeleccionadoId(creado.id);
              setDetalle(creado);
              setPasoActivo(2);
              setMensajeExito(`Programa ${creado.codigo} creado en estado ${creado.estado}.`);
              void cargarProgramas();
            }}
          />
        ) : !detalle ? (
          <EmptyState
            icon={<GraduationCap className="h-5 w-5" />}
            title="Selecciona o crea un programa"
            description="Los pasos de fondos y elegibilidad requieren un programa existente."
          />
        ) : pasoActivo === 2 ? (
          <ProgramaPasoFondos
            programa={detalle}
            donantes={donantes}
            onActualizado={(act, msg) => {
              setDetalle(act);
              setMensajeExito(msg);
              void cargarProgramas();
              void cargarCatalogosAuxiliares();
            }}
            onContinuarPaso3={() => setPasoActivo(3)}
          />
        ) : (
          <ProgramaPasoElegibilidad
            programa={detalle}
            universidades={universidades}
            onActualizado={(act, msg) => {
              setDetalle(act);
              setMensajeExito(msg);
              void cargarProgramas();
            }}
          />
        )}
      </section>
    </div>
  );
}
