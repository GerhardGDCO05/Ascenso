"use client";

import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import {
  ArrowRight,
  Download,
  GraduationCap,
  History,
  PauseCircle,
  RefreshCw,
  Search,
  ShieldCheck,
  Users,
} from "lucide-react";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import { CLASE_BOTON_SECUNDARIO } from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import { formatearFecha, formatearFechaHora } from "@/lib/api/ms-becas/formatters";
import { buscarBecariosHistorial } from "@/lib/api/ms-becas/historial.service";
import type {
  BecaResumenDto,
  EstadoBecaAuditoriaDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const TAMANO_PAGINA = 10;

function referenciaHistorial(beca?: BecaResumenDto): string {
  if (!beca) return "Beca registrada";
  return codigoVisible(beca.codigoBeca) || `Otorgada el ${formatearFecha(beca.fechaOtorgamiento)}`;
}

type FiltroEstadoCliente = "" | "ACTIVA" | "SUSPENDIDA" | "CONCLUIDA" | "REVOCADA";

const PILLS_ESTADO: ReadonlyArray<{ value: FiltroEstadoCliente; label: string }> = [
  { value: "", label: "Todos" },
  { value: "ACTIVA", label: "Activos" },
  { value: "SUSPENDIDA", label: "Suspendidos" },
  { value: "CONCLUIDA", label: "Concluidos" },
  { value: "REVOCADA", label: "Revocados" },
];

export function HistorialView() {
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [becasCatalogo, setBecasCatalogo] = useState<BecaResumenDto[]>([]);

  const [pagina, setPagina] = useState(1);
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<FiltroEstadoCliente>("");

  const [items, setItems] = useState<EstadoBecaAuditoriaDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [catalogosCargados, setCatalogosCargados] = useState(false);
  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const cargarAuxiliares = useCallback(async () => {
    const [progRes, perRes, becasRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
      consultarBecas({ pagina: 1, tamanoPagina: 50 }),
    ]);

    const listaProgramas =
      progRes.status === "fulfilled" ? (progRes.value.items ?? []) : [];
    const listaPeriodos = perRes.status === "fulfilled" ? (perRes.value ?? []) : [];

    if (progRes.status === "fulfilled") setProgramas(listaProgramas);
    if (perRes.status === "fulfilled") setPeriodos(listaPeriodos);
    if (becasRes.status === "fulfilled") setBecasCatalogo(becasRes.value.items ?? []);

    const periodoInicial =
      listaPeriodos.find((p) => p.esActual)?.id ?? listaPeriodos[0]?.id ?? "";
    if (periodoInicial) {
      setPeriodoFiltro((prev) => prev || periodoInicial);
    } else if (listaProgramas[0]?.id) {
      setProgramaFiltro((prev) => prev || listaProgramas[0]!.id);
    }

    setCatalogosCargados(true);
  }, []);

  useEffect(() => {
    void cargarAuxiliares();
  }, [cargarAuxiliares]);

  const cargarHistorial = useCallback(async () => {
    if (!catalogosCargados) {
      return;
    }

    if (!programaFiltro && !periodoFiltro) {
      setItems([]);
      setTotalRegistros(0);
      setErrorLista(null);
      setCargando(false);
      return;
    }

    setCargando(true);
    setErrorLista(null);
    try {
      const res = await buscarBecariosHistorial({
        programaId: programaFiltro || undefined,
        periodoId: periodoFiltro || undefined,
        pagina,
        tamanoPagina: TAMANO_PAGINA,
      });
      setItems(res.elementos ?? []);
      setTotalRegistros(res.totalElementos ?? 0);
    } catch (err) {
      setItems([]);
      setTotalRegistros(0);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [catalogosCargados, pagina, programaFiltro, periodoFiltro]);

  useEffect(() => {
    void cargarHistorial();
  }, [cargarHistorial]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    becasCatalogo.forEach((b) => {
      if (b.nombrePrograma && !mapa.has(b.programaBecaId)) {
        mapa.set(b.programaBecaId, b.nombrePrograma);
      }
    });
    return mapa;
  }, [programas, becasCatalogo]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaBecas = useMemo(() => {
    const mapa = new Map<string, BecaResumenDto>();
    becasCatalogo.forEach((b) => mapa.set(b.becaId, b));
    return mapa;
  }, [becasCatalogo]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    becasCatalogo.forEach((b) => mapa.set(b.becaId, referenciaBeca(b)));
    return mapa;
  }, [programas, periodos, becasCatalogo]);

  const itemsVisibles = useMemo(() => {
    const termino = busqueda.trim().toLowerCase();
    return items.filter((item) => {
      if (estadoFiltro && item.estadoActual.toUpperCase() !== estadoFiltro) {
        return false;
      }
      if (!termino) return true;
      const beca = mapaBecas.get(item.becaId);
      const programa = mapaProgramas.get(item.programaBecaId) ?? "";
      const periodo = mapaPeriodos.get(item.periodoAcademicoId) ?? "";
      const haystack = [
        referenciaHistorial(beca),
        beca?.numeroDocumentoEstudiante ?? "",
        programa,
        periodo,
        etiquetaCodigo(item.estadoActual),
      ]
        .join(" ")
        .toLowerCase();
      return haystack.includes(termino);
    });
  }, [items, estadoFiltro, busqueda, mapaBecas, mapaProgramas, mapaPeriodos]);

  const kpis = useMemo(() => {
    const activas = items.filter((i) => i.estadoActual.toUpperCase() === "ACTIVA").length;
    const concluidas = items.filter((i) =>
      ["CONCLUIDA", "RENOVADA"].includes(i.estadoActual.toUpperCase()),
    ).length;
    const incidencias = items.filter((i) =>
      ["SUSPENDIDA", "REVOCADA"].includes(i.estadoActual.toUpperCase()),
    ).length;
    return { activas, concluidas, incidencias };
  }, [items]);

  function manejarExportarCsv() {
    const encabezados = [
      "Referencia de beca",
      "Documento del Estudiante",
      "Programa",
      "Periodo Académico",
      "Avance",
      "Último Cambio",
      "Estado Actual",
    ];
    const filas = itemsVisibles.map((item) => {
      const beca = mapaBecas.get(item.becaId);
      return [
        referenciaHistorial(beca),
        beca?.numeroDocumentoEstudiante ?? "No disponible",
        mapaProgramas.get(item.programaBecaId) ?? "Programa de beca",
        mapaPeriodos.get(item.periodoAcademicoId) ?? "Periodo registrado",
        beca ? `${beca.periodosCursados} / ${beca.duracionTotalPeriodos} periodos` : "—",
        formatearFechaHora(item.fechaUltimoCambio),
        etiquetaCodigo(item.estadoActual),
      ];
    });
    descargarCsv("historial-becarios", encabezados, filas, ";");
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Historial de Becarios
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Explora la trayectoria acumulada de estudiantes becados, cadenas de renovación y
            estado histórico de sus beneficios.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => void cargarHistorial()}
            disabled={cargando}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
          <button
            type="button"
            onClick={manejarExportarCsv}
            disabled={itemsVisibles.length === 0}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <Download className="h-3.5 w-3.5" />
            Exportar listado (CSV)
          </button>
        </div>
      </section>

      {/* 4 KPIs */}
      <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <KpiCard
          label="Registros en consulta"
          value={String(totalRegistros)}
          accentColor="blue"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#EFF6FF] text-[#2563EB]">
              <Users className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Becas registradas con historial</span>}
        />
        <KpiCard
          label="Activos en página"
          value={String(kpis.activas)}
          accentColor="emerald"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#DCFCE7] text-[#15803D]">
              <ShieldCheck className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Beneficios vigentes visibles</span>}
        />
        <KpiCard
          label="Concluidos / Renovados"
          value={String(kpis.concluidas)}
          accentColor="slate"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#F1F5F9] text-[#475569]">
              <GraduationCap className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">En esta página</span>}
        />
        <KpiCard
          label="Suspendidos o revocados"
          value={String(kpis.incidencias)}
          accentColor="amber"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEF3C7] text-[#B45309]">
              <PauseCircle className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Con alerta histórica en esta página</span>}
        />
      </section>

      {/* Filtros */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="text"
              value={busqueda}
              onChange={(event) => setBusqueda(event.target.value)}
              placeholder="Filtrar en página por código de beca, cédula o programa..."
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <select
            value={programaFiltro}
            onChange={(event) => {
              setProgramaFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por programa de beca"
          >
            <option value="">Todos los programas</option>
            {programas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
          </select>

          <select
            value={periodoFiltro}
            onChange={(event) => {
              setPeriodoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por periodo académico"
          >
            <option value="">Todos los periodos</option>
            {periodos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.codigo} · {p.nombre}
              </option>
            ))}
          </select>
        </div>

        <div className="mt-3 flex flex-wrap items-center gap-1.5">
          {PILLS_ESTADO.map((pill) => {
            const activo = estadoFiltro === pill.value;
            return (
              <button
                key={pill.label}
                type="button"
                onClick={() => setEstadoFiltro(pill.value)}
                className={`h-8 rounded-full border px-3 text-xs font-semibold transition-colors ${
                  activo
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                    : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                }`}
              >
                {pill.label}
              </button>
            );
          })}
        </div>
      </section>

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setErrorLista(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {/* Tabla */}
      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        {cargando ? (
          <div className="space-y-3 p-5">
            {Array.from({ length: 5 }).map((_, idx) => (
              <Skeleton key={idx} className="h-14 w-full rounded-lg" />
            ))}
          </div>
        ) : !programaFiltro && !periodoFiltro && !errorLista ? (
          <div className="p-6">
            <EmptyState
              icon={<History className="h-5 w-5" />}
              title="Selecciona un programa o periodo académico"
              description="Para consultar el historial de becarios, elige al menos un programa de beca o un periodo académico en los filtros superiores."
            />
          </div>
        ) : itemsVisibles.length === 0 && !errorLista ? (
          <div className="p-6">
            <EmptyState
              icon={<History className="h-5 w-5" />}
              title="No se encontraron registros en el historial"
              description={
                busqueda || programaFiltro || periodoFiltro || estadoFiltro
                  ? "Ajusta los filtros de programa, periodo o estado para consultar otros registros."
                  : "Aún no existen eventos consolidados de becas para mostrar en el historial institucional."
              }
            />
          </div>
        ) : itemsVisibles.length > 0 ? (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] border-collapse text-left">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Beca / Estudiante</th>
                    <th className="px-4 py-3">Programa</th>
                    <th className="px-4 py-3">Periodo académico</th>
                    <th className="px-4 py-3">Avance</th>
                    <th className="px-4 py-3">Último hito</th>
                    <th className="px-4 py-3">Estado actual</th>
                    <th className="px-4 py-3 text-right">Acción</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-sm">
                  {itemsVisibles.map((item) => {
                    const beca = mapaBecas.get(item.becaId);
                    const programa =
                      mapaProgramas.get(item.programaBecaId) ?? "Programa de beca";
                    const periodo =
                      mapaPeriodos.get(item.periodoAcademicoId) ?? "Periodo registrado";

                    return (
                      <tr
                        key={item.becaId}
                        className="transition-colors hover:bg-[#FFF7ED]/35"
                      >
                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {referenciaHistorial(beca)}
                          </div>
                          <div className="text-xs text-[#64748B]">
                            {beca?.numeroDocumentoEstudiante || "Estudiante registrado"}
                          </div>
                        </td>
                        <td className="px-4 py-3.5 text-xs font-medium text-[#0F172A]">
                          {programa}
                        </td>
                        <td className="px-4 py-3.5 text-xs text-[#475569]">{periodo}</td>
                        <td className="px-4 py-3.5 text-xs text-[#475569]">
                          {beca
                            ? `${beca.periodosCursados} / ${beca.duracionTotalPeriodos} periodos`
                            : "—"}
                        </td>
                        <td className="px-4 py-3.5 text-xs text-[#64748B]">
                          {formatearFechaHora(item.fechaUltimoCambio)}
                        </td>
                        <td className="px-4 py-3.5">
                          <Badge variant={varianteEstado(item.estadoActual)}>
                            {etiquetaCodigo(item.estadoActual)}
                          </Badge>
                        </td>
                        <td className="px-4 py-3.5 text-right">
                          <Link
                            href={`/becas/historial/${referenciaRuta(item.postulanteEstudianteId)}`}
                            className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
                          >
                            Ver historial
                            <ArrowRight className="h-3.5 w-3.5" />
                          </Link>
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
              etiquetaEntidad="registros"
            />
          </>
        ) : null}
      </section>
    </div>
  );
}
