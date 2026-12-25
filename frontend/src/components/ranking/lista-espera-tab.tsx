"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import {
  ArrowUpCircle,
  CheckCircle2,
  Clock3,
  Filter,
  ListOrdered,
  RefreshCw,
  Sparkles,
  UserCheck,
  UserPlus,
  X,
} from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { badgeEstadoListaEspera } from "@/components/evaluacion/etiquetas-dominio";
import { PromoverCandidatoModal } from "@/components/ranking/promover-candidato-modal";
import {
  esErrorListaEsperaSinCandidatos,
  formatearFechaHoraCaracas,
  formatearMonedaUsd,
  humanizarErrorRanking,
  resolverEtiquetaActorInterno,
  resolverEtiquetaPostulacion,
} from "@/components/ranking/ranking-utils";
import { VacanteLiberadaModal } from "@/components/ranking/vacante-liberada-modal";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  obtenerListaEsperaConvocatoria,
  obtenerSiguienteCandidatoListaEspera,
} from "@/lib/api/ms-pos/lista-espera.service";
import type {
  EntradaListaEsperaDto,
  EstadoListaEspera,
  ListaEsperaConvocatoriaDto,
  PromocionListaEsperaDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

const TAMANO_PAGINA = 10;

type FiltroEstadoListaEspera = "" | EstadoListaEspera;

export interface ListaEsperaTabProps {
  convocatoriaId: string;
  puedeConsolidar: boolean;
  codigosPostulacion: ReadonlyMap<string, string>;
  resolverNombreActor: (id?: string | null) => string | null;
  onNotificarExito: (mensaje: string) => void;
  onLimpiarAvisoGlobal?: () => void;
  versionRefrescoExterno?: number;
}

export function ListaEsperaTab({
  convocatoriaId,
  puedeConsolidar,
  codigosPostulacion,
  resolverNombreActor,
  onNotificarExito,
  onLimpiarAvisoGlobal,
  versionRefrescoExterno = 0,
}: ListaEsperaTabProps) {
  const [filtroEstado, setFiltroEstado] = useState<FiltroEstadoListaEspera>("");
  const [pagina, setPagina] = useState(1);

  const [listaEspera, setListaEspera] = useState<ListaEsperaConvocatoriaDto | null>(null);
  const [siguienteCandidato, setSiguienteCandidato] = useState<EntradaListaEsperaDto | null>(null);
  const [sinSiguienteCandidato, setSinSiguienteCandidato] = useState(false);

  const [cargando, setCargando] = useState(false);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [errorSiguiente, setErrorSiguiente] = useState<unknown>(null);

  const [ultimaPromocion, setUltimaPromocion] = useState<PromocionListaEsperaDto | null>(null);
  const [modalVacanteAbierto, setModalVacanteAbierto] = useState(false);
  const [modalPromoverEstado, setModalPromoverEstado] = useState<{
    open: boolean;
    modo: "siguiente" | "entrada";
    entrada: EntradaListaEsperaDto | null;
  }>({
    open: false,
    modo: "siguiente",
    entrada: null,
  });

  const solicitudRef = useRef(0);
  const abortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    setPagina(1);
    setFiltroEstado("");
    setUltimaPromocion(null);
    setModalVacanteAbierto(false);
    setModalPromoverEstado({ open: false, modo: "siguiente", entrada: null });
  }, [convocatoriaId]);

  const cargarDatos = useCallback(async () => {
    if (!esGuidValido(convocatoriaId)) {
      setListaEspera(null);
      setSiguienteCandidato(null);
      setSinSiguienteCandidato(false);
      setErrorLista(null);
      setErrorSiguiente(null);
      return;
    }

    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const solicitudId = ++solicitudRef.current;

    setCargando(true);
    setErrorLista(null);
    setErrorSiguiente(null);

    const [resLista, resSiguiente] = await Promise.allSettled([
      obtenerListaEsperaConvocatoria(
        convocatoriaId,
        {
          estado: filtroEstado || undefined,
          pagina,
          tamano: TAMANO_PAGINA,
        },
        controller.signal,
      ),
      obtenerSiguienteCandidatoListaEspera(convocatoriaId, controller.signal),
    ]);

    if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
      return;
    }

    if (resLista.status === "fulfilled") {
      setListaEspera(resLista.value);
    } else {
      setErrorLista(resLista.reason);
    }

    if (resSiguiente.status === "fulfilled") {
      setSiguienteCandidato(resSiguiente.value);
      setSinSiguienteCandidato(false);
    } else if (esErrorListaEsperaSinCandidatos(resSiguiente.reason)) {
      setSiguienteCandidato(null);
      setSinSiguienteCandidato(true);
      setErrorSiguiente(null);
    } else {
      setSiguienteCandidato(null);
      setSinSiguienteCandidato(false);
      setErrorSiguiente(resSiguiente.reason);
    }

    setCargando(false);
  }, [convocatoriaId, filtroEstado, pagina]);

  useEffect(() => {
    void cargarDatos();
    return () => {
      abortRef.current?.abort();
    };
  }, [cargarDatos, versionRefrescoExterno]);

  function manejarVacanteRegistrada(entradaActualizada: EntradaListaEsperaDto) {
    const etiqueta = resolverEtiquetaPostulacion(
      entradaActualizada.postulacionId,
      codigosPostulacion,
    );
    setUltimaPromocion(null);
    onNotificarExito(
      `Vacante liberada registrada. La postulación ${etiqueta} (#${entradaActualizada.posicionOrden}) pasó a Elegible por vacante.`,
    );
    void cargarDatos();
  }

  function manejarPromocionExitosa(promocion: PromocionListaEsperaDto) {
    onLimpiarAvisoGlobal?.();
    setUltimaPromocion(promocion);
    void cargarDatos();
  }

  const entradas = listaEspera?.entradas.items ?? [];
  const totalEntradasFiltradas = listaEspera?.entradas.total ?? 0;
  const sinCandidatosEnEspera = (listaEspera?.totalEnEspera ?? 0) === 0;
  const siguienteEstadoMeta = siguienteCandidato
    ? badgeEstadoListaEspera(siguienteCandidato.estado)
    : null;
  const hayErrorCargaInicial = Boolean(errorLista) && listaEspera === null;

  return (
    <div className="space-y-5">
      {errorLista ? (
        <ProblemAlert error={humanizarErrorRanking(errorLista, codigosPostulacion)} />
      ) : null}

      {!hayErrorCargaInicial &&
        (cargando && !listaEspera ? (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard
              label="Total en lista de espera"
              value={String(listaEspera?.totalEnListaEspera ?? 0)}
              accentColor="slate"
              icon={<ListOrdered className="h-4 w-4 text-[#0F172A]" />}
              footer={<span className="text-[#475569]">Registros totales de la convocatoria</span>}
            />
            <KpiCard
              label="En espera"
              value={String(listaEspera?.totalEnEspera ?? 0)}
              accentColor="blue"
              icon={<Clock3 className="h-4 w-4 text-[#3B82F6]" />}
              footer={<span className="text-[#475569]">Aguardando liberación de vacante</span>}
            />
            <KpiCard
              label="Elegibles por vacante"
              value={String(listaEspera?.totalElegiblesPorVacante ?? 0)}
              accentColor="amber"
              icon={<UserPlus className="h-4 w-4 text-[#F59E0B]" />}
              footer={<span className="text-[#475569]">Listas para verificar y promover</span>}
            />
            <KpiCard
              label="Promovidas"
              value={String(listaEspera?.totalPromovidas ?? 0)}
              accentColor="emerald"
              icon={<UserCheck className="h-4 w-4 text-[#10B981]" />}
              footer={<span className="text-[#475569]">Habilitadas para adjudicación</span>}
            />
          </div>
        ))}

      {ultimaPromocion && (
        <section className="rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] p-4 text-xs text-[#166534]">
          <div className="flex items-start justify-between gap-3">
            <div className="space-y-1.5">
              <div className="flex flex-wrap items-center gap-2">
                <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
                <span className="font-semibold">
                  Promoción completada para{" "}
                  <span className="font-mono">
                    {resolverEtiquetaPostulacion(
                      ultimaPromocion.entrada.postulacionId,
                      codigosPostulacion,
                    )}
                  </span>{" "}
                  (posición #{ultimaPromocion.entrada.posicionOrden})
                </span>
                {ultimaPromocion.habilitadaParaAdjudicacion && (
                  <Badge variant="success" dot>
                    Habilitada para adjudicación
                  </Badge>
                )}
              </div>
              <p className="leading-relaxed text-[#15803D]">
                Disponibilidad verificada al promover:{" "}
                <strong className="tabular-nums">
                  {ultimaPromocion.disponibilidadVerificada.cuposDisponiblesEfectivos}
                </strong>{" "}
                {ultimaPromocion.disponibilidadVerificada.cuposDisponiblesEfectivos === 1
                  ? "cupo efectivo"
                  : "cupos efectivos"}{" "}
                y presupuesto efectivo de{" "}
                <strong className="tabular-nums">
                  {formatearMonedaUsd(
                    ultimaPromocion.disponibilidadVerificada.presupuestoDisponibleEfectivo,
                  )}{" "}
                  {ultimaPromocion.disponibilidadVerificada.moneda}
                </strong>
                .
              </p>
            </div>
            <button
              type="button"
              onClick={() => setUltimaPromocion(null)}
              aria-label="Cerrar resumen de promoción"
              className="rounded p-1 text-[#166534] opacity-75 transition-opacity hover:opacity-100"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        </section>
      )}

      {!hayErrorCargaInicial && (
        <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <Sparkles className="h-4 w-4 text-[#F97316]" />
              <h2 className="font-display text-sm font-semibold text-[#0F172A]">
                Siguiente candidato en orden
              </h2>
            </div>

            <PermissionGate permission="evaluaciones:consolidar">
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  disabled={sinCandidatosEnEspera}
                  title={
                    sinCandidatosEnEspera
                      ? "No hay postulaciones en estado En espera para marcar como elegibles por vacante."
                      : undefined
                  }
                  onClick={() => setModalVacanteAbierto(true)}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5] disabled:cursor-not-allowed disabled:opacity-55"
                >
                  <UserPlus className="h-3.5 w-3.5" />
                  Registrar vacante liberada
                </button>
                <button
                  type="button"
                  disabled={!siguienteCandidato}
                  onClick={() =>
                    setModalPromoverEstado({
                      open: true,
                      modo: "siguiente",
                      entrada: siguienteCandidato,
                    })
                  }
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-55"
                >
                  <ArrowUpCircle className="h-3.5 w-3.5" />
                  Promover siguiente en orden
                </button>
              </div>
            </PermissionGate>
          </div>

          {cargando && !siguienteCandidato && !sinSiguienteCandidato && !errorSiguiente ? (
            <Skeleton className="h-20 w-full rounded-xl" />
          ) : errorSiguiente ? (
            <ProblemAlert error={humanizarErrorRanking(errorSiguiente, codigosPostulacion)} />
          ) : sinSiguienteCandidato || !siguienteCandidato ? (
            <EmptyState
              icon={<ListOrdered className="h-5 w-5" />}
              title="Sin candidatos pendientes en lista de espera"
              description="No hay postulaciones en estado En espera o Elegible por vacante disponibles para promover en esta convocatoria."
            />
          ) : (
            <div className="flex flex-col gap-3 rounded-xl border border-[#FED7AA] bg-[#FFF7ED]/70 p-4 sm:flex-row sm:items-center sm:justify-between">
              <div className="flex items-start gap-3">
                <span className="inline-flex h-10 min-w-10 shrink-0 items-center justify-center rounded-xl bg-[#F97316] px-2.5 font-display text-sm font-bold text-white tabular-nums">
                  #{siguienteCandidato.posicionOrden}
                </span>
                <div className="space-y-1 text-xs">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-mono text-sm font-bold text-[#0F172A]">
                      {resolverEtiquetaPostulacion(
                        siguienteCandidato.postulacionId,
                        codigosPostulacion,
                      )}
                    </span>
                    {siguienteEstadoMeta && (
                      <Badge variant={siguienteEstadoMeta.variant} dot>
                        {siguienteEstadoMeta.label}
                      </Badge>
                    )}
                  </div>
                  <p className="text-[#475569]">
                    Ingreso a lista: {formatearFechaHoraCaracas(siguienteCandidato.fechaIngreso)}
                    {siguienteCandidato.fechaElegibilidad
                      ? ` · Elegible desde ${formatearFechaHoraCaracas(siguienteCandidato.fechaElegibilidad)}`
                      : ""}
                  </p>
                </div>
              </div>

              <div className="text-left sm:text-right">
                <span className="text-[11px] font-medium text-[#64748B]">
                  Monto estimado de beca
                </span>
                <p className="font-display text-lg font-bold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(siguienteCandidato.montoEstimadoBecaSnapshot)}
                </p>
              </div>
            </div>
          )}
        </section>
      )}

      <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
          <div className="w-full sm:max-w-xs">
            <label
              htmlFor="filtro-estado-lista-espera"
              className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
            >
              <Filter className="h-3.5 w-3.5 text-[#64748B]" />
              Estado en lista de espera
            </label>
            <select
              id="filtro-estado-lista-espera"
              value={filtroEstado}
              onChange={(event) => {
                setFiltroEstado(event.target.value as FiltroEstadoListaEspera);
                setPagina(1);
              }}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
            >
              <option value="">Todos los estados</option>
              <option value="EN_ESPERA">En espera</option>
              <option value="ELEGIBLE_POR_VACANTE">Elegible por vacante</option>
              <option value="PROMOVIDA">Promovida</option>
            </select>
          </div>

          <button
            type="button"
            onClick={() => void cargarDatos()}
            disabled={cargando}
            className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 text-[#F97316] ${cargando ? "animate-spin" : ""}`}
            />
            Actualizar
          </button>
        </div>
      </section>

      {!hayErrorCargaInicial && (
        <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          {cargando ? (
            <div className="space-y-3 p-5">
              <Skeleton className="h-10 w-full rounded-lg" />
              <Skeleton className="h-12 w-full rounded-lg" />
              <Skeleton className="h-12 w-full rounded-lg" />
            </div>
          ) : entradas.length === 0 ? (
            <div className="p-6">
              <EmptyState
                icon={<ListOrdered className="h-5 w-5" />}
                title="Sin registros en la lista de espera"
                description={
                  filtroEstado
                    ? "No hay postulaciones en el estado seleccionado para esta convocatoria."
                    : "La lista de espera se poblará automáticamente cuando se confirme el ranking definitivo de la convocatoria."
                }
              />
            </div>
          ) : (
            <>
              <div className="overflow-x-auto">
                <table className="w-full min-w-[760px] border-collapse text-left text-xs">
                  <thead>
                    <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                      <th className="px-4 py-3">Orden</th>
                      <th className="px-4 py-3">Postulación</th>
                      <th className="px-4 py-3">Monto estimado</th>
                      <th className="px-4 py-3">Estado</th>
                      <th className="px-4 py-3">Fechas</th>
                      <th className="px-4 py-3">Promoción</th>
                      {puedeConsolidar && <th className="px-4 py-3 text-right">Acciones</th>}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#F1F5F9]">
                    {entradas.map((entrada) => {
                      const estadoMeta = badgeEstadoListaEspera(entrada.estado);
                      const esPromovible =
                        entrada.estado === "EN_ESPERA" ||
                        entrada.estado === "ELEGIBLE_POR_VACANTE";
                      const esSiguienteEnTurno =
                        esPromovible &&
                        siguienteCandidato !== null &&
                        entrada.id === siguienteCandidato.id;

                      return (
                        <tr key={entrada.id} className="transition-colors hover:bg-[#F8FAFC]/80">
                          <td className="px-4 py-3.5 align-top">
                            <span className="inline-flex h-7 min-w-7 items-center justify-center rounded-lg bg-[#F1F5F9] px-2 font-display text-xs font-bold text-[#0F172A] tabular-nums">
                              #{entrada.posicionOrden}
                            </span>
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            <span className="font-mono text-xs font-semibold text-[#0F172A]">
                              {resolverEtiquetaPostulacion(
                                entrada.postulacionId,
                                codigosPostulacion,
                              )}
                            </span>
                          </td>

                          <td className="px-4 py-3.5 align-top font-semibold text-[#0F172A] tabular-nums">
                            {formatearMonedaUsd(entrada.montoEstimadoBecaSnapshot)}
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            <Badge variant={estadoMeta.variant} dot>
                              {estadoMeta.label}
                            </Badge>
                          </td>

                          <td className="px-4 py-3.5 align-top text-[11px] text-[#475569]">
                            <div>Ingreso: {formatearFechaHoraCaracas(entrada.fechaIngreso)}</div>
                            {entrada.fechaElegibilidad && (
                              <div className="mt-0.5">
                                Elegible: {formatearFechaHoraCaracas(entrada.fechaElegibilidad)}
                              </div>
                            )}
                            {entrada.fechaPromocion && (
                              <div className="mt-0.5 font-medium text-[#166534]">
                                Promovida: {formatearFechaHoraCaracas(entrada.fechaPromocion)}
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3.5 align-top text-[11px] text-[#475569]">
                            {entrada.estado === "PROMOVIDA" ? (
                              <div className="space-y-0.5">
                                <div className="font-medium text-[#0F172A]">
                                  {resolverEtiquetaActorInterno(
                                    entrada.promovidoPorUsuarioId,
                                    resolverNombreActor,
                                  )}
                                </div>
                                {entrada.motivoPromocion && (
                                  <p className="max-w-xs leading-relaxed text-[#64748B]">
                                    {entrada.motivoPromocion}
                                  </p>
                                )}
                              </div>
                            ) : (
                              <span className="text-[#94A3B8]">—</span>
                            )}
                          </td>

                          {puedeConsolidar && (
                            <td className="px-4 py-3.5 text-right align-top">
                              {esSiguienteEnTurno ? (
                                <PermissionGate permission="evaluaciones:consolidar">
                                  <button
                                    type="button"
                                    onClick={() =>
                                      setModalPromoverEstado({
                                        open: true,
                                        modo: "entrada",
                                        entrada,
                                      })
                                    }
                                    className="inline-flex items-center gap-1 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1.5 text-[11px] font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                                  >
                                    <ArrowUpCircle className="h-3.5 w-3.5" />
                                    Promover
                                  </button>
                                </PermissionGate>
                              ) : esPromovible ? (
                                <span
                                  title="La promoción respeta el orden estricto de la lista de espera."
                                  className="inline-flex items-center rounded-md border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1 text-[11px] font-medium text-[#64748B]"
                                >
                                  En turno #{entrada.posicionOrden}
                                </span>
                              ) : (
                                <span className="text-[11px] font-medium text-[#166534]">
                                  Promovida
                                </span>
                              )}
                            </td>
                          )}
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              <Pagination
                pagina={pagina}
                tamanoPagina={TAMANO_PAGINA}
                totalRegistros={totalEntradasFiltradas}
                onChangePagina={setPagina}
                etiquetaEntidad="entradas en lista de espera"
              />
            </>
          )}
        </section>
      )}

      <PermissionGate permission="evaluaciones:consolidar">
        <VacanteLiberadaModal
          open={modalVacanteAbierto}
          convocatoriaId={convocatoriaId}
          codigosPostulacion={codigosPostulacion}
          onClose={() => setModalVacanteAbierto(false)}
          onRegistrada={manejarVacanteRegistrada}
        />
      </PermissionGate>

      <PermissionGate permission="evaluaciones:consolidar">
        <PromoverCandidatoModal
          open={modalPromoverEstado.open}
          convocatoriaId={convocatoriaId}
          modo={modalPromoverEstado.modo}
          entradaObjetivo={modalPromoverEstado.entrada}
          codigosPostulacion={codigosPostulacion}
          onClose={() => setModalPromoverEstado((prev) => ({ ...prev, open: false }))}
          onPromovida={manejarPromocionExitosa}
        />
      </PermissionGate>
    </div>
  );
}
