"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBeca } from "@/lib/api/ms-becas/presentacion-beca";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import {
  AlertTriangle,
  ArrowDown,
  ArrowLeft,
  ArrowRight,
  CheckCircle2,
  FileCheck2,
  GraduationCap,
  History,
  Lock,
  RefreshCw,
  ShieldCheck,
} from "lucide-react";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import { CLASE_BOTON_SECUNDARIO } from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerBeca } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  formatearFechaHora,
  formatearMonedaUsd,
} from "@/lib/api/ms-becas/formatters";
import { obtenerFichaHistorialBecario } from "@/lib/api/ms-becas/historial.service";
import type {
  BecaDto,
  FichaHistorialAuditoriaDto,
} from "@/lib/api/ms-becas/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const TAMANO_HECHOS = 25;

type FiltroEntidad = "" | "BECA" | "OFERTA_BECA" | "COMPROMISO_BECARIO";

const CHIPS_ENTIDAD: ReadonlyArray<{ value: FiltroEntidad; label: string }> = [
  { value: "", label: "Todos" },
  { value: "BECA", label: "Beca" },
  { value: "OFERTA_BECA", label: "Ofertas" },
  { value: "COMPROMISO_BECARIO", label: "Compromisos" },
];

export function HistorialBecarioDetalleView({
  postulanteId,
}: {
  postulanteId: string;
}) {
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);

  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [paginaHechos, setPaginaHechos] = useState(1);
  const [filtroEntidad, setFiltroEntidad] = useState<FiltroEntidad>("");

  const [ficha, setFicha] = useState<FichaHistorialAuditoriaDto | null>(null);
  const [detallesBecas, setDetallesBecas] = useState<Map<string, BecaDto>>(new Map());
  const [cargando, setCargando] = useState(true);
  const [errorFicha, setErrorFicha] = useState<unknown>(null);

  const cargarCatalogos = useCallback(async () => {
    const [progRes, perRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
    ]);
    if (progRes.status === "fulfilled") setProgramas(progRes.value.items ?? []);
    if (perRes.status === "fulfilled") setPeriodos(perRes.value ?? []);
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  const cargarFicha = useCallback(async () => {
    setCargando(true);
    setErrorFicha(null);
    try {
      const data = await obtenerFichaHistorialBecario(postulanteId, {
        periodoId: periodoFiltro || undefined,
        pagina: paginaHechos,
        tamanoPagina: TAMANO_HECHOS,
      });
      setFicha(data);

      const idsUnicos = Array.from(new Set((data.becas ?? []).map((b) => b.becaId)));
      if (idsUnicos.length > 0) {
        const resultados = await Promise.allSettled(
          idsUnicos.map((id) => obtenerBeca(id)),
        );
        const mapa = new Map<string, BecaDto>();
        resultados.forEach((res) => {
          if (res.status === "fulfilled") {
            mapa.set(res.value.becaId, res.value);
          }
        });
        setDetallesBecas(mapa);
      } else {
        setDetallesBecas(new Map());
      }
    } catch (err) {
      setFicha(null);
      setErrorFicha(err);
    } finally {
      setCargando(false);
    }
  }, [postulanteId, periodoFiltro, paginaHechos]);

  useEffect(() => {
    void cargarFicha();
  }, [cargarFicha]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    detallesBecas.forEach((b) => {
      if (b.nombrePrograma && !mapa.has(b.programaBecaId)) {
        mapa.set(b.programaBecaId, b.nombrePrograma);
      }
    });
    return mapa;
  }, [programas, detallesBecas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    detallesBecas.forEach((b) => mapa.set(b.becaId, referenciaBeca(b)));
    return mapa;
  }, [programas, periodos, detallesBecas]);

  const becasOrdenadas = useMemo(() => {
    if (!ficha) return [];
    return [...(ficha.becas ?? [])].sort(
      (a, b) =>
        new Date(a.fechaUltimoCambio).getTime() -
        new Date(b.fechaUltimoCambio).getTime(),
    );
  }, [ficha]);

  const totalDesembolsado = useMemo(() => {
    let suma = 0;
    detallesBecas.forEach((b) => {
      suma += b.montoDesembolsadoPeriodoActual || 0;
    });
    return suma;
  }, [detallesBecas]);

  const becaPrincipal = useMemo(() => {
    const activa = becasOrdenadas.find((b) => b.estadoActual.toUpperCase() === "ACTIVA");
    return activa ?? becasOrdenadas[becasOrdenadas.length - 1] ?? null;
  }, [becasOrdenadas]);

  const detallePrincipal = becaPrincipal
    ? detallesBecas.get(becaPrincipal.becaId) ?? null
    : null;

  const hechosFiltrados = useMemo(() => {
    const lista = ficha?.hechos?.elementos ?? [];
    if (!filtroEntidad) return lista;
    return lista.filter((h) => h.tipoEntidad === filtroEntidad);
  }, [ficha, filtroEntidad]);

  const errorFichaHumanizado = useMemo(
    () => (errorFicha ? humanizarErrorServidor(errorFicha, mapaNombresErrores) : null),
    [errorFicha, mapaNombresErrores],
  );

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <Link
            href="/becas/historial"
            className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Volver al directorio de historial
          </Link>
          <h1 className="mt-2 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Historial Integral del Becario
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Consulta la trayectoria completa de becas, cambios de estado, compromisos y alertas
            de doble beneficio del estudiante.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <select
            value={periodoFiltro}
            onChange={(event) => {
              setPeriodoFiltro(event.target.value);
              setPaginaHechos(1);
            }}
            className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar hechos por periodo académico"
          >
            <option value="">Todos los periodos</option>
            {periodos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.codigo} · {p.nombre}
              </option>
            ))}
          </select>

          <button
            type="button"
            onClick={() => void cargarFicha()}
            disabled={cargando}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
        </div>
      </div>

      {Boolean(errorFichaHumanizado) && (
        <ProblemAlert
          error={errorFichaHumanizado}
          onDismiss={() => setErrorFicha(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {cargando ? (
        <div className="space-y-4">
          <Skeleton className="h-28 w-full rounded-2xl" />
          <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
            <Skeleton className="h-96 rounded-2xl lg:col-span-8" />
            <Skeleton className="h-80 rounded-2xl lg:col-span-4" />
          </div>
        </div>
      ) : ficha ? (
        <>
          {/* Banner prominente de Alerta de Doble Beneficio */}
          {ficha.tieneConflictoDobleBeneficio && (
            <div className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-4 text-sm text-[#991B1B]">
              <div className="flex items-start gap-3">
                <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-[#DC2626]" />
                <div className="space-y-1">
                  <p className="font-bold">Alerta de doble beneficio detectada</p>
                  <p className="text-xs leading-relaxed">
                    Este estudiante registra más de una beca activa en el mismo periodo académico.
                    Verifica la compatibilidad de acumulación de los programas involucrados:
                  </p>
                  <ul className="mt-1 list-inside list-disc space-y-0.5 text-xs font-medium">
                    {(ficha.alertasDobleBeneficio ?? []).map((alerta) => {
                      const periodoNombre =
                        mapaPeriodos.get(alerta.periodoAcademicoId) ?? "Periodo académico";
                      const becasTexto = alerta.becaIds
                        .map((id) => referenciaBeca(detallesBecas.get(id)))
                        .join(", ");
                      const programasTexto = alerta.programaBecaIds
                        .map((id) => mapaProgramas.get(id) ?? "Programa de beca")
                        .join(" · ");
                      return (
                        <li key={alerta.periodoAcademicoId}>
                          <strong>{periodoNombre}:</strong> {becasTexto} ({programasTexto})
                        </li>
                      );
                    })}
                  </ul>
                </div>
              </div>
            </div>
          )}

          {/* Tarjeta resumen del becario */}
          <section className="flex flex-col justify-between gap-5 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs lg:flex-row lg:items-center">
            <div className="flex items-center gap-4">
              <span className="flex h-14 w-14 shrink-0 items-center justify-center rounded-full bg-[#F97316] text-white shadow-xs">
                <GraduationCap className="h-7 w-7" />
              </span>
              <div>
                <div className="flex flex-wrap items-center gap-2">
                  <h2 className="font-display text-lg font-bold text-[#0F172A]">
                    {codigoVisible(detallePrincipal?.codigoBeca) || "Expediente de estudiante becado"}
                  </h2>
                  {becaPrincipal && (
                    <Badge variant={varianteEstado(becaPrincipal.estadoActual)}>
                      {etiquetaCodigo(becaPrincipal.estadoActual)}
                    </Badge>
                  )}
                </div>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  {becaPrincipal
                    ? mapaProgramas.get(becaPrincipal.programaBecaId) ?? "Programa de beca"
                    : "Sin programa asociado"}
                </p>
              </div>
            </div>

            <div className="grid grid-cols-3 gap-6 border-t border-[#F1F5F9] pt-4 lg:border-l lg:border-t-0 lg:pl-6 lg:pt-0">
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Becas en cadena
                </p>
                <p className="mt-0.5 font-display text-xl font-bold text-[#0F172A] tabular-nums">
                  {becasOrdenadas.length}
                </p>
              </div>
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Periodos cursados
                </p>
                <p className="mt-0.5 font-display text-xl font-bold text-[#0F172A] tabular-nums">
                  {detallePrincipal
                    ? `${detallePrincipal.periodosCursados} / ${detallePrincipal.duracionTotalPeriodos}`
                    : "—"}
                </p>
              </div>
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Desembolsado (periodo)
                </p>
                <p className="mt-0.5 font-display text-xl font-bold text-[#15803D] tabular-nums">
                  {formatearMonedaUsd(totalDesembolsado)}
                </p>
              </div>
            </div>
          </section>

          {/* Layout 2 columnas: Línea de tiempo + Cadena de becas */}
          <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-12">
            {/* Línea de tiempo */}
            <section className="overflow-hidden rounded-2xl border border-[#E2E8F0] bg-white shadow-xs lg:col-span-8">
              <div className="flex flex-col justify-between gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center">
                <h3 className="flex items-center gap-2 font-display text-base font-bold text-[#0F172A]">
                  <History className="h-4 w-4 text-[#EA580C]" />
                  Línea de tiempo de hitos
                </h3>
                <div className="flex flex-wrap items-center gap-1.5">
                  {CHIPS_ENTIDAD.map((chip) => {
                    const activo = filtroEntidad === chip.value;
                    return (
                      <button
                        key={chip.label}
                        type="button"
                        onClick={() => setFiltroEntidad(chip.value)}
                        className={`h-7 rounded-full border px-2.5 text-xs font-semibold transition-colors ${
                          activo
                            ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                            : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                        }`}
                      >
                        {chip.label}
                      </button>
                    );
                  })}
                </div>
              </div>

              {hechosFiltrados.length === 0 ? (
                <div className="p-6">
                  <EmptyState
                    icon={<History className="h-5 w-5" />}
                    title="No hay hitos registrados para este filtro"
                    description="Prueba seleccionando otra categoría o mostrando todos los periodos."
                  />
                </div>
              ) : (
                <div className="divide-y divide-[#F1F5F9] px-5">
                  {hechosFiltrados.map((hecho, idx) => {
                    const becaHecho = detallesBecas.get(hecho.becaId);
                    const codigoBeca = referenciaBeca(becaHecho);
                    const periodoNombre =
                      mapaPeriodos.get(hecho.periodoAcademicoId) ?? "Periodo";
                    const transicion = hecho.estadoAnterior
                      ? `${etiquetaCodigo(hecho.estadoAnterior)} → ${etiquetaCodigo(
                          hecho.estadoNuevo,
                        )}`
                      : etiquetaCodigo(hecho.estadoNuevo);

                    return (
                      <div key={`${hecho.entidadReferenciaId}-${idx}`} className="flex gap-3.5 py-4">
                        <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[#F8FAFC] text-[#EA580C] ring-1 ring-[#E2E8F0]">
                          {hecho.tipoEntidad === "COMPROMISO_BECARIO" ? (
                            <FileCheck2 className="h-4 w-4" />
                          ) : hecho.estadoNuevo.toUpperCase() === "ACTIVA" ? (
                            <CheckCircle2 className="h-4 w-4 text-[#15803D]" />
                          ) : (
                            <GraduationCap className="h-4 w-4" />
                          )}
                        </span>

                        <div className="min-w-0 flex-1">
                          <div className="flex flex-col justify-between gap-1 sm:flex-row sm:items-center">
                            <p className="text-sm font-semibold text-[#0F172A]">
                              {etiquetaCodigo(hecho.tipoEntidad)} · {transicion}
                            </p>
                            <span className="shrink-0 text-xs text-[#64748B]">
                              {formatearFechaHora(hecho.fechaHecho)}
                            </span>
                          </div>

                          <p className="mt-1 text-xs leading-relaxed text-[#475569]">
                            {textoVisible(hecho.motivoJustificado, "—")}
                          </p>

                          <div className="mt-2 flex flex-wrap items-center gap-1.5">
                            <Badge variant="neutral">{codigoBeca}</Badge>
                            <Badge variant="info">{periodoNombre}</Badge>
                            {hecho.operacionConOtp && (
                              <Badge variant="success">
                                <span className="inline-flex items-center gap-1">
                                  <ShieldCheck className="h-3 w-3" />
                                  Verificado en dos pasos
                                </span>
                              </Badge>
                            )}
                            {hecho.estadoTerminalIrreversible && (
                              <Badge variant="danger">
                                <span className="inline-flex items-center gap-1">
                                  <Lock className="h-3 w-3" />
                                  Irreversible
                                </span>
                              </Badge>
                            )}
                          </div>
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}

              <Pagination
                pagina={ficha.hechos?.pagina ?? paginaHechos}
                tamanoPagina={ficha.hechos?.tamanoPagina ?? TAMANO_HECHOS}
                totalRegistros={ficha.hechos?.totalElementos ?? 0}
                onChangePagina={setPaginaHechos}
                etiquetaEntidad="hitos"
              />
            </section>

            {/* Cadena de becas */}
            <aside className="space-y-4 rounded-2xl border border-[#E2E8F0] bg-white p-5 shadow-xs lg:sticky lg:top-6 lg:col-span-4">
              <h3 className="flex items-center gap-2 font-display text-base font-bold text-[#0F172A]">
                <GraduationCap className="h-4 w-4 text-[#EA580C]" />
                Cadena de becas del estudiante
              </h3>

              {becasOrdenadas.length === 0 ? (
                <p className="text-xs text-[#64748B]">
                  No hay becas vinculadas para este estudiante.
                </p>
              ) : (
                <div className="space-y-2">
                  {becasOrdenadas.map((beca, index) => {
                    const detalle = detallesBecas.get(beca.becaId);
                    const esActiva = beca.estadoActual.toUpperCase() === "ACTIVA";
                    return (
                      <div key={beca.becaId}>
                        {index > 0 && (
                          <div className="flex justify-center py-1.5">
                            <span className="inline-flex items-center gap-1 rounded-full bg-[#F1F5F9] px-2.5 py-0.5 text-[10px] font-semibold text-[#475569]">
                              <ArrowDown className="h-3 w-3" />
                              Continuidad de beca
                            </span>
                          </div>
                        )}
                        <div
                          className={`rounded-xl border p-3.5 text-xs ${
                            esActiva
                              ? "border-[#FED7AA] bg-[#FFF7ED]/60"
                              : "border-[#E2E8F0] bg-[#F8FAFC]"
                          }`}
                        >
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-bold text-[#0F172A]">
                              {referenciaBeca(detalle)}
                            </span>
                            <Badge variant={varianteEstado(beca.estadoActual)}>
                              {etiquetaCodigo(beca.estadoActual)}
                            </Badge>
                          </div>
                          <p className="mt-1 font-medium text-[#334155]">
                            {mapaProgramas.get(beca.programaBecaId) ?? "Programa de beca"}
                          </p>
                          <p className="mt-0.5 text-[#64748B]">
                            {mapaPeriodos.get(beca.periodoAcademicoId) ?? "Periodo registrado"}
                          </p>
                          {detalle && (
                            <p className="mt-1 text-[#475569] tabular-nums">
                              Desembolsado:{" "}
                              <strong>
                                {formatearMonedaUsd(detalle.montoDesembolsadoPeriodoActual)}
                              </strong>
                            </p>
                          )}
                          <div className="mt-2 flex justify-end">
                            <Link
                              href={`/becas/otorgadas?becaId=${referenciaRuta(beca.becaId)}`}
                              className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                            >
                              Ver ficha de beca
                              <ArrowRight className="h-3 w-3" />
                            </Link>
                          </div>
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </aside>
          </div>
        </>
      ) : null}
    </div>
  );
}
