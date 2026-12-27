"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent, type ReactNode } from "react";
import {
  BadgeCheck,
  CheckCircle2,
  FileSpreadsheet,
  FileText,
  GraduationCap,
  HandCoins,
  HeartHandshake,
  RefreshCw,
  SearchCheck,
  ShieldCheck,
  TrendingUp,
  UserCheck,
  Users,
  X,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { AuditoriaSubnav } from "@/components/auditoria/auditoria-subnav";
import { abreviar, formatearFechaHora, humanizarCodigo } from "@/components/auditoria/auditoria-utils";
import { Badge } from "@/components/ui/badge";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  exportarReporteImpactoDonante,
  obtenerConstanciaExportacion,
  obtenerReporteImpactoDonante,
} from "@/lib/api/ms-aud/impacto-donantes.service";
import type {
  CeldaAgregadaDto,
  ExportacionImpactoDto,
  FormatoExportacionImpacto,
  ReporteImpactoDonanteDto,
} from "@/lib/api/ms-aud/types";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarDonantes } from "@/lib/api/ms-prg/donantes.service";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { DonanteResumenDto, ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { consultarUniversidades, obtenerUniversidadPorId } from "@/lib/api/ms-prg/universidades.service";
import { tienePermiso } from "@/lib/auth/permissions";

const CLASE_SELECT =
  "h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F1F5F9] disabled:text-[#94A3B8]";

const CATEGORIAS_ESPECIALES: Record<string, string> = {
  OTROS: "Otros (grupos pequeños)",
  SIN_DATO: "Sin dato",
};

const FORMATO_MONEDA = (moneda: string) =>
  new Intl.NumberFormat("es-VE", { style: "currency", currency: moneda, maximumFractionDigits: 2 });

function formatearMonto(monto: number, moneda: string): string {
  try {
    return FORMATO_MONEDA(moneda).format(monto);
  } catch {
    return `${monto.toLocaleString("es-VE")} ${moneda}`;
  }
}

function descargarBlob(archivo: Blob, nombre: string) {
  const url = URL.createObjectURL(archivo);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombre;
  document.body.appendChild(enlace);
  enlace.click();
  enlace.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

interface ResultadoExportacion {
  formato: FormatoExportacionImpacto;
  codigoVerificacion: string | null;
  hashSha256: string | null;
  nombreArchivo: string;
}

/**
 * HU-33A/HU-33B (`RF-33`): reporte de impacto agregado y anonimizado de un donante, con
 * exportación sellada (PDF/Excel) y comprobación de autenticidad por código de verificación.
 */
export function ImpactoDonantesView() {
  const { data: session } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const puedeExportar = tienePermiso(permisos, "reportes:exportar_impacto_donante");

  const [donantes, setDonantes] = useState<DonanteResumenDto[]>([]);
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [nombresUniversidades, setNombresUniversidades] = useState<Map<string, string>>(new Map());
  const [nombresCarreras, setNombresCarreras] = useState<Map<string, string>>(new Map());
  const [cargandoDonantes, setCargandoDonantes] = useState(true);
  const [errorCatalogo, setErrorCatalogo] = useState<unknown>(null);

  const [donanteId, setDonanteId] = useState("");
  const [programaId, setProgramaId] = useState("");
  const [periodoId, setPeriodoId] = useState("");

  const [reporte, setReporte] = useState<ReporteImpactoDonanteDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const [exportando, setExportando] = useState<FormatoExportacionImpacto | null>(null);
  const [errorExportacion, setErrorExportacion] = useState<unknown>(null);
  const [exportacion, setExportacion] = useState<ResultadoExportacion | null>(null);

  useEffect(() => {
    let cancelado = false;
    void Promise.allSettled([
      consultarDonantes({ pagina: 1, tamanoPagina: 100 }),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
    ]).then(([resDonantes, resProgramas, resPeriodos, resUniversidades]) => {
      if (cancelado) return;
      if (resDonantes.status === "fulfilled") setDonantes(resDonantes.value.items);
      else setErrorCatalogo(resDonantes.reason);
      if (resProgramas.status === "fulfilled") setProgramas(resProgramas.value.items);
      if (resPeriodos.status === "fulfilled") setPeriodos(resPeriodos.value);
      if (resUniversidades.status === "fulfilled") {
        setNombresUniversidades(new Map(resUniversidades.value.items.map((u) => [u.id, u.nombre])));
      }
      setCargandoDonantes(false);
    });
    return () => {
      cancelado = true;
    };
  }, []);

  const opcionesDonantes: OpcionCombobox[] = useMemo(
    () =>
      donantes.map((d) => ({
        valor: d.id,
        etiqueta: d.razonSocialNombre,
        detalle: `${humanizarCodigo(d.tipoDonante)} · ${d.identificacionFiscal}`,
        textoBusqueda: `${d.razonSocialNombre} ${d.identificacionFiscal}`,
      })),
    [donantes],
  );

  const donanteSeleccionado = donantes.find((d) => d.id === donanteId) ?? null;
  const nombresProgramas = useMemo(
    () => new Map(programas.map((p) => [p.id, `${p.codigo} · ${p.nombre}`])),
    [programas],
  );

  const cargarReporte = useCallback(
    async (signal?: AbortSignal) => {
      if (!donanteId) {
        setReporte(null);
        return;
      }
      setCargando(true);
      setError(null);
      try {
        const datos = await obtenerReporteImpactoDonante(donanteId, { periodoId, programaId }, signal);
        setReporte(datos);
      } catch (e) {
        if (signal?.aborted) return;
        setReporte(null);
        setError(e);
      } finally {
        if (!signal?.aborted) setCargando(false);
      }
    },
    [donanteId, periodoId, programaId],
  );

  useEffect(() => {
    const controlador = new AbortController();
    void cargarReporte(controlador.signal);
    return () => controlador.abort();
  }, [cargarReporte]);

  // Nombres de carreras: se piden solo las universidades que aparecen en el reporte.
  useEffect(() => {
    if (!reporte) return;
    const ids = new Set<string>();
    reporte.distribucionPorUniversidad.forEach((c) => ids.add(c.categoria));
    reporte.casosIndividuales.forEach((c) => c.universidadAliadaId && ids.add(c.universidadAliadaId));
    const pendientes = [...ids].filter((id) => /^[0-9a-f-]{36}$/i.test(id));
    if (pendientes.length === 0) return;
    let cancelado = false;
    void Promise.allSettled(pendientes.map((id) => obtenerUniversidadPorId(id))).then((resultados) => {
      if (cancelado) return;
      setNombresCarreras((previo) => {
        const mapa = new Map(previo);
        resultados.forEach((r) => {
          if (r.status === "fulfilled") r.value.carreras.forEach((c) => mapa.set(c.id, c.nombre));
        });
        return mapa;
      });
    });
    return () => {
      cancelado = true;
    };
  }, [reporte]);

  async function exportar(formato: FormatoExportacionImpacto) {
    if (!donanteId) return;
    setExportando(formato);
    setErrorExportacion(null);
    try {
      const resultado = await exportarReporteImpactoDonante(donanteId, formato, { periodoId, programaId });
      descargarBlob(resultado.archivo, resultado.nombreArchivo);
      setExportacion({
        formato,
        codigoVerificacion: resultado.codigoVerificacion,
        hashSha256: resultado.hashSha256,
        nombreArchivo: resultado.nombreArchivo,
      });
    } catch (e) {
      setErrorExportacion(e);
    } finally {
      setExportando(null);
    }
  }

  const etiquetaUniversidad = (id: string) =>
    CATEGORIAS_ESPECIALES[id] ?? nombresUniversidades.get(id) ?? "Universidad aliada";
  const etiquetaCarrera = (id: string) => CATEGORIAS_ESPECIALES[id] ?? nombresCarreras.get(id) ?? "Carrera";
  const etiquetaRango = (codigo: string) => CATEGORIAS_ESPECIALES[codigo] ?? humanizarCodigo(codigo);

  const hayFiltros = Boolean(programaId || periodoId);

  return (
    <div className="space-y-6">
      <AuditoriaSubnav />

      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Reportería a Donantes</Badge>
            <span className="text-xs text-[#64748B]">Datos agregados y anonimizados</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Reporte de Impacto a Donantes
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Cuántos becarios financia cada donante, cómo se ejecutan sus aportes y qué resultados académicos logran.
          </p>
        </div>

        {puedeExportar && (
          <div className="flex shrink-0 flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={() => void exportar("xlsx")}
              disabled={!reporte || exportando !== null}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {exportando === "xlsx" ? (
                <RefreshCw className="h-4 w-4 animate-spin text-[#475569]" />
              ) : (
                <FileSpreadsheet className="h-4 w-4 text-[#16A34A]" />
              )}
              <span>Exportar Excel</span>
            </button>
            <button
              type="button"
              onClick={() => void exportar("pdf")}
              disabled={!reporte || exportando !== null}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
            >
              {exportando === "pdf" ? <RefreshCw className="h-4 w-4 animate-spin" /> : <FileText className="h-4 w-4" />}
              <span>Exportar PDF sellado</span>
            </button>
          </div>
        )}
      </div>

      <ProblemAlert error={errorExportacion} onDismiss={() => setErrorExportacion(null)} />

      {exportacion && (
        <div role="status" className="flex items-start gap-3 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]">
          <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" />
          <div className="min-w-0 flex-1">
            <p className="font-semibold">
              Se descargó «{exportacion.nombreArchivo}» con el sello institucional
            </p>
            <p className="mt-0.5 text-xs">
              Código de verificación:{" "}
              <span className="font-mono font-semibold">{exportacion.codigoVerificacion ?? "—"}</span>
              {exportacion.hashSha256 && (
                <>
                  {" "}· Huella SHA-256: <span className="font-mono" title={exportacion.hashSha256}>{abreviar(exportacion.hashSha256, 12, 8)}</span>
                </>
              )}
              . El donante puede comprobar la autenticidad con este código.
            </p>
          </div>
          <button
            type="button"
            onClick={() => setExportacion(null)}
            aria-label="Ocultar aviso de exportación"
            className="rounded p-0.5 opacity-70 hover:opacity-100"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
      )}

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4 lg:flex-row lg:items-end">
          <div className="flex flex-1 flex-wrap items-end gap-2.5">
            <div className="flex min-w-[280px] flex-1 flex-col gap-1 lg:max-w-md">
              <span className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Donante</span>
              <ComboboxBuscable
                opciones={opcionesDonantes}
                valor={donanteId}
                onSeleccionar={(valor) => {
                  setDonanteId(valor);
                  setExportacion(null);
                }}
                placeholder="Busca por nombre o RIF…"
                ariaLabel="Seleccionar donante"
                cargando={cargandoDonantes}
                textoSinResultados="No hay donantes con ese nombre"
                mostrarBotonLimpiar
              />
            </div>
            <label className="flex min-w-[200px] flex-col gap-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
              Programa
              <select value={programaId} onChange={(e) => setProgramaId(e.target.value)} className={CLASE_SELECT}>
                <option value="">Todos los programas</option>
                {programas.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.codigo} · {p.nombre}
                  </option>
                ))}
              </select>
            </label>
            <label className="flex min-w-[180px] flex-col gap-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
              Periodo académico
              <select value={periodoId} onChange={(e) => setPeriodoId(e.target.value)} className={CLASE_SELECT}>
                <option value="">Todos los periodos</option>
                {periodos.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.nombre}
                  </option>
                ))}
              </select>
            </label>
          </div>
          <div className="flex items-center gap-2">
            {hayFiltros && (
              <button
                type="button"
                onClick={() => {
                  setProgramaId("");
                  setPeriodoId("");
                }}
                className="inline-flex h-10 items-center rounded-lg px-3 text-xs font-semibold text-[#EA580C] hover:bg-[#FFF7ED]"
              >
                Limpiar filtros
              </button>
            )}
            <button
              type="button"
              onClick={() => void cargarReporte()}
              disabled={!donanteId}
              className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-50"
            >
              <RefreshCw className="h-4 w-4" />
              <span>Actualizar</span>
            </button>
          </div>
        </div>

        <ProblemAlert error={errorCatalogo} className="m-4" />
        <ProblemAlert error={error} className="m-4" />

        {!donanteId ? (
          <div className="p-6">
            <EmptyState
              icon={<HeartHandshake className="h-5 w-5" />}
              title="Elige un donante para ver su impacto"
              description="El reporte muestra solo datos agregados. Los casos individuales aparecen únicamente si el becario dio su consentimiento a ese donante."
            />
          </div>
        ) : cargando ? (
          <div className="grid grid-cols-1 gap-4 p-6 md:grid-cols-4">
            {[0, 1, 2, 3].map((i) => (
              <Skeleton key={i} className="h-28 w-full" />
            ))}
          </div>
        ) : reporte ? (
          <div className="flex flex-wrap items-center gap-x-6 gap-y-1 px-4 py-3 text-xs text-[#475569]">
            <span>
              <span className="font-semibold text-[#0F172A]">{donanteSeleccionado?.razonSocialNombre}</span> financia{" "}
              {reporte.programasFinanciados.length} programa{reporte.programasFinanciados.length === 1 ? "" : "s"}
            </span>
            <span>Datos al {formatearFechaHora(reporte.fechaCorte)}</span>
          </div>
        ) : null}
      </section>

      {donanteId && reporte && !cargando && (
        <>
          {reporte.numeroBecariosFinanciados === 0 && reporte.ejecucion.length === 0 ? (
            <EmptyState
              icon={<HandCoins className="h-5 w-5" />}
              title="Este donante todavía no tiene impacto registrado"
              description="Aparecerá cuando sus aportes se asignen a un programa y se activen becas."
            />
          ) : (
            <>
              <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-4">
                <KpiCard
                  label="Becarios financiados"
                  value={reporte.numeroBecariosFinanciados.toLocaleString("es-VE")}
                  accentColor="orange"
                  icon={<Users className="h-5 w-5 text-[#F97316]" />}
                  footer={<span className="text-[#475569]">En los programas que financia</span>}
                />
                <KpiCard
                  label="Becarios activos"
                  value={reporte.becariosActivos.toLocaleString("es-VE")}
                  accentColor="emerald"
                  icon={<UserCheck className="h-5 w-5 text-[#10B981]" />}
                  footer={<span className="text-[#475569]">Becas en curso</span>}
                />
                <KpiCard
                  label="Becas finalizadas"
                  value={reporte.becasFinalizadas.toLocaleString("es-VE")}
                  accentColor="blue"
                  icon={<GraduationCap className="h-5 w-5 text-[#3B82F6]" />}
                  footer={<span className="text-[#475569]">Ciclos completados</span>}
                />
                <KpiCard
                  label="Promedio académico"
                  value={reporte.promedioAcademicoGeneral != null ? reporte.promedioAcademicoGeneral.toFixed(2) : "—"}
                  accentColor="amber"
                  icon={<TrendingUp className="h-5 w-5 text-[#D97706]" />}
                  footer={
                    <span className="text-[#475569]">
                      De {reporte.becariosConPromedio.toLocaleString("es-VE")} becarios con notas
                    </span>
                  }
                />
              </div>

              <Tarjeta titulo="Ejecución presupuestaria" subtitulo="Aportado vs. desembolsado, separado por moneda" icono={<HandCoins className="h-4 w-4" />}>
                {reporte.ejecucion.length === 0 ? (
                  <p className="text-xs text-[#64748B]">Aún no hay aportes asignados a programas.</p>
                ) : (
                  <div className="space-y-4">
                    {reporte.ejecucion.map((e) => {
                      const porcentaje = Math.min(100, Math.max(0, e.porcentajeEjecucion));
                      return (
                        <div key={e.moneda}>
                          <div className="flex flex-wrap items-baseline justify-between gap-2 text-xs">
                            <span className="font-semibold text-[#0F172A]">{e.moneda}</span>
                            <span className="text-[#475569]">
                              {formatearMonto(e.totalDesembolsado, e.moneda)} de {formatearMonto(e.totalAportado, e.moneda)}
                              <span className="ml-2 font-bold text-[#EA580C]">{e.porcentajeEjecucion.toFixed(1)}%</span>
                            </span>
                          </div>
                          <div className="mt-1.5 h-2.5 overflow-hidden rounded-full bg-[#F1F5F9]">
                            <div className="h-full rounded-full bg-[#F97316]" style={{ width: `${porcentaje}%` }} />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                )}
              </Tarjeta>

              <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
                <Distribucion titulo="Por universidad" celdas={reporte.distribucionPorUniversidad} etiqueta={etiquetaUniversidad} />
                <Distribucion titulo="Por carrera" celdas={reporte.distribucionPorCarrera} etiqueta={etiquetaCarrera} />
                <Distribucion titulo="Por rango de ingreso familiar" celdas={reporte.distribucionPorRangoIngreso} etiqueta={etiquetaRango} />
              </div>
              <p className="-mt-2 text-[11px] text-[#64748B]">
                Para proteger el anonimato, los grupos con muy pocos becarios se suman en «Otros». Nunca se muestra el ingreso exacto.
              </p>

              <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
                <div className="flex items-center justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                  <div>
                    <h2 className="flex items-center gap-2 text-sm font-semibold text-[#0F172A]">
                      <BadgeCheck className="h-4 w-4 text-[#F97316]" /> Casos individuales con consentimiento
                    </h2>
                    <p className="text-[11px] text-[#64748B]">
                      Solo becarios que autorizaron aparecer en el reporte de este donante. Pueden revocarlo cuando quieran.
                    </p>
                  </div>
                  <Badge variant="neutral">{reporte.casosIndividuales.length}</Badge>
                </div>
                {reporte.casosIndividuales.length === 0 ? (
                  <p className="px-4 py-6 text-center text-xs text-[#64748B]">
                    Ningún becario ha dado su consentimiento para este donante.
                  </p>
                ) : (
                  <div className="overflow-x-auto">
                    <table className="w-full text-left text-sm">
                      <thead>
                        <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          <th className="px-4 py-3">Programa</th>
                          <th className="px-4 py-3">Universidad</th>
                          <th className="px-4 py-3">Carrera</th>
                          <th className="px-4 py-3">Rango de ingreso</th>
                          <th className="px-4 py-3 text-right">Último promedio</th>
                          <th className="px-4 py-3">Estado</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[#F1F5F9]">
                        {reporte.casosIndividuales.map((c) => (
                          <tr key={c.becaId} className="hover:bg-[#F8FAFC]">
                            <td className="px-4 py-3 text-xs font-semibold text-[#0F172A]">
                              {nombresProgramas.get(c.programaBecaId) ?? "Programa de becas"}
                            </td>
                            <td className="px-4 py-3 text-xs text-[#475569]">
                              {c.universidadAliadaId ? etiquetaUniversidad(c.universidadAliadaId) : "—"}
                            </td>
                            <td className="px-4 py-3 text-xs text-[#475569]">
                              {c.carreraId ? etiquetaCarrera(c.carreraId) : "—"}
                            </td>
                            <td className="px-4 py-3 text-xs text-[#475569]">
                              {c.rangoIngresoFamiliar ? etiquetaRango(c.rangoIngresoFamiliar) : "—"}
                            </td>
                            <td className="px-4 py-3 text-right font-mono text-xs tabular-nums text-[#0F172A]">
                              {c.ultimoPromedioAcademico != null ? c.ultimoPromedioAcademico.toFixed(2) : "—"}
                            </td>
                            <td className="px-4 py-3">
                              <Badge variant={c.activa ? "success" : "neutral"} dot>
                                {c.activa ? "Activa" : "Finalizada"}
                              </Badge>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>
            </>
          )}
        </>
      )}

      <VerificarConstancia nombreDonante={(id) => donantes.find((d) => d.id === id)?.razonSocialNombre} />
    </div>
  );
}

function Tarjeta({
  titulo,
  subtitulo,
  icono,
  children,
}: {
  titulo: string;
  subtitulo?: string;
  icono?: ReactNode;
  children: ReactNode;
}) {
  return (
    <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
      <h2 className="flex items-center gap-2 text-sm font-semibold text-[#0F172A]">
        {icono && <span className="text-[#F97316]">{icono}</span>}
        {titulo}
      </h2>
      {subtitulo && <p className="mt-0.5 text-[11px] text-[#64748B]">{subtitulo}</p>}
      <div className="mt-4">{children}</div>
    </section>
  );
}

function Distribucion({
  titulo,
  celdas,
  etiqueta,
}: {
  titulo: string;
  celdas: CeldaAgregadaDto[];
  etiqueta: (categoria: string) => string;
}) {
  const total = celdas.reduce((suma, c) => suma + c.becarios, 0);
  const ordenadas = [...celdas].sort((a, b) => b.becarios - a.becarios);
  return (
    <Tarjeta titulo={titulo} subtitulo={`${total.toLocaleString("es-VE")} becarios`}>
      {ordenadas.length === 0 ? (
        <p className="text-xs text-[#64748B]">Sin datos para mostrar.</p>
      ) : (
        <ul className="space-y-3">
          {ordenadas.map((c) => {
            const porcentaje = total === 0 ? 0 : (c.becarios * 100) / total;
            return (
              <li key={c.categoria}>
                <div className="flex items-baseline justify-between gap-2 text-xs">
                  <span className="truncate text-[#0F172A]" title={etiqueta(c.categoria)}>
                    {etiqueta(c.categoria)}
                  </span>
                  <span className="shrink-0 font-semibold tabular-nums text-[#0F172A]">
                    {c.becarios} <span className="font-normal text-[#64748B]">({porcentaje.toFixed(0)}%)</span>
                  </span>
                </div>
                <div className="mt-1 h-1.5 overflow-hidden rounded-full bg-[#F1F5F9]">
                  <div
                    className={`h-full rounded-full ${c.categoria === "OTROS" || c.categoria === "SIN_DATO" ? "bg-[#CBD5E1]" : "bg-[#3B82F6]"}`}
                    style={{ width: `${porcentaje}%` }}
                  />
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </Tarjeta>
  );
}

function VerificarConstancia({ nombreDonante }: { nombreDonante: (id: string) => string | undefined }) {
  const [codigo, setCodigo] = useState("");
  const [constancia, setConstancia] = useState<ExportacionImpactoDto | null>(null);
  const [verificando, setVerificando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const codigoValido = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(codigo.trim());

  async function verificar(evento: FormEvent) {
    evento.preventDefault();
    if (!codigoValido) return;
    setVerificando(true);
    setError(null);
    setConstancia(null);
    try {
      setConstancia(await obtenerConstanciaExportacion(codigo));
    } catch (e) {
      setError(e);
    } finally {
      setVerificando(false);
    }
  }

  return (
    <Tarjeta
      titulo="Verificar un reporte exportado"
      subtitulo="Pega el código de verificación impreso en el PDF o Excel para confirmar que es auténtico."
      icono={<SearchCheck className="h-4 w-4" />}
    >
      <form onSubmit={verificar} className="flex flex-col gap-2 sm:flex-row">
        <input
          value={codigo}
          onChange={(e) => setCodigo(e.target.value)}
          placeholder="Ej.: 3f2a9c1e-7b4d-4e8a-9c2f-1a2b3c4d5e6f"
          aria-label="Código de verificación"
          className="h-10 flex-1 rounded-lg border border-[#E2E8F0] px-3 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
        />
        <button
          type="submit"
          disabled={!codigoValido || verificando}
          className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
        >
          {verificando ? <RefreshCw className="h-4 w-4 animate-spin" /> : <ShieldCheck className="h-4 w-4 text-[#16A34A]" />}
          Verificar
        </button>
      </form>
      {codigo.trim() && !codigoValido && (
        <p className="mt-1.5 text-[11px] text-[#B91C1C]">El código tiene el formato de 36 caracteres con guiones.</p>
      )}
      <ProblemAlert error={error} className="mt-3" />
      {constancia && (
        <div className="mt-4 rounded-lg border border-[#BBF7D0] bg-[#F0FDF4] p-4">
          <p className="flex items-center gap-2 text-sm font-semibold text-[#166534]">
            <CheckCircle2 className="h-4 w-4" /> Reporte auténtico emitido por la Fundación
          </p>
          <dl className="mt-3 grid grid-cols-1 gap-x-6 gap-y-2 text-xs sm:grid-cols-2">
            <Dato etiqueta="Donante" valor={nombreDonante(constancia.donanteId) ?? "Donante registrado"} />
            <Dato etiqueta="Formato" valor={constancia.formato.toUpperCase()} />
            <Dato etiqueta="Generado" valor={formatearFechaHora(constancia.fechaGeneracion)} />
            <Dato etiqueta="Datos al" valor={formatearFechaHora(constancia.fechaCorteDatos)} />
            <Dato etiqueta="Becarios en el reporte" valor={constancia.numeroBecarios.toLocaleString("es-VE")} />
            <Dato etiqueta="Sello institucional" valor={constancia.selloInstitucionalIncluido ? "Incluido" : "No incluido"} />
            <div className="sm:col-span-2">
              <dt className="text-[#64748B]">Huella SHA-256 del archivo</dt>
              <dd className="mt-0.5 break-all font-mono text-[11px] text-[#0F172A]">{constancia.hashSha256}</dd>
            </div>
          </dl>
        </div>
      )}
    </Tarjeta>
  );
}

function Dato({ etiqueta, valor }: { etiqueta: string; valor: string }) {
  return (
    <div className="flex justify-between gap-3 sm:block">
      <dt className="text-[#64748B]">{etiqueta}</dt>
      <dd className="font-semibold text-[#0F172A]">{valor}</dd>
    </div>
  );
}
